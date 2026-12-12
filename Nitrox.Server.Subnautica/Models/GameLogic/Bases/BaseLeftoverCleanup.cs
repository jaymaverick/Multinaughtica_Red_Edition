using System.Collections.Generic;
using System.Linq;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Bases;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Bases;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;

namespace Nitrox.Server.Subnautica.Models.GameLogic.Bases;

/// <summary>
///     Drops the stored cracks and water of a base that lie in cells without a piece (see <see cref="BaseLeftoverRules" />): after a piece of the base was deconstructed
///     (<see cref="BuildingManager.RemoveLeftoversAsync" />) and for every base of a save that is loaded (<c>WorldService</c>). Every change is logged with the tag [BaseLeftovers].
/// </summary>
internal static class BaseLeftoverCleanup
{
    public const string LOG_TAG = "[BaseLeftovers]";

    /// <summary>
    ///     Finds the cracks of <paramref name="buildEntity" /> that are leftovers and replaces its water by the cleaned water. The cracks are returned, not removed: a loaded save drops
    ///     them from the list of children, a running server destroys them as entities and tells the players.
    /// </summary>
    /// <param name="when">For the log: what made the server look (a piece deconstructed, the save loaded).</param>
    public static List<BaseLeakEntity> Clean(BuildEntity buildEntity, ILogger logger, string when)
    {
        // A cleanup must never stop a save from loading or a deconstruction from being stored: whatever goes wrong here leaves the base as it was
        try
        {
            return FindAndCleanLeftovers(buildEntity, logger, when);
        }
        catch (Exception exception)
        {
            logger.ZLogError(exception, $"{LOG_TAG} {when}: the cracks and water of base {buildEntity.Id} could not be checked and are left as they are");
            return [];
        }
    }

    private static List<BaseLeakEntity> FindAndCleanLeftovers(BuildEntity buildEntity, ILogger logger, string when)
    {
        List<BaseLeakEntity> leftoverCracks = [];
        BaseData baseData = buildEntity.BaseData;
        if (baseData == null)
        {
            return leftoverCracks;
        }

        bool hasCracks = buildEntity.ChildEntities.OfType<BaseLeakEntity>().Any();
        bool hasWater = buildEntity.Metadata is BaseFloodMetadata { FlatValueGrid: not null };
        if (!hasCracks && !hasWater)
        {
            return leftoverCracks;
        }

        if (!BaseCellGrid.TryCreate(baseData.BaseShape, baseData.Anchor, baseData.Cells, baseData.PreCompressionSize, out BaseCellGrid grid, out string reason))
        {
            logger.ZLogWarning($"{LOG_TAG} {when}: the cracks and water of base {buildEntity.Id} are left as they are, {reason}");
            return leftoverCracks;
        }

        foreach (BaseLeakEntity crack in buildEntity.ChildEntities.OfType<BaseLeakEntity>())
        {
            if (BaseLeftoverRules.IsLeftoverCrack(grid, crack.RelativeCell))
            {
                leftoverCracks.Add(crack);
                logger.ZLogInformation($"{LOG_TAG} {when}: crack {crack.Id} of base {buildEntity.Id} at cell {crack.RelativeCell} (health {crack.Health:F0}) is in a cell without a piece and is removed");
            }
        }

        if (buildEntity.Metadata is BaseFloodMetadata { FlatValueGrid: { } water })
        {
            switch (BaseLeftoverRules.CleanWater(grid, water, out float[] cleaned, out int wetCells, out int clearedCells))
            {
                case BaseLeftoverRules.WaterCleanResult.Cleaned:
                    buildEntity.Metadata = new BaseFloodMetadata(cleaned);
                    logger.ZLogInformation($"{LOG_TAG} {when}: water of base {buildEntity.Id} removed from {clearedCells} of its {wetCells} wet cells, those cells have no piece");
                    break;
                case BaseLeftoverRules.WaterCleanResult.Disagrees:
                    logger.ZLogWarning($"{LOG_TAG} {when}: {clearedCells} of the {wetCells} wet cells of base {buildEntity.Id} have no piece; that is too many to be a removed room, the water is left as it is");
                    break;
            }
        }

        return leftoverCracks;
    }
}

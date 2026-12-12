using System.Collections.Generic;
using System.Linq;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Subnautica.DataStructures.GameLogic;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Bases;
using static System.FormattableString;

namespace Nitrox.Server.Subnautica.Models.GameLogic.Bases;

/// <summary>
///     The cracks the server keeps for the bases (<see cref="BaseLeakEntity" />, children of a <see cref="BuildEntity" />), for the admin command <c>/cracks</c>: a crack the
///     clients apply as damage without any leak to weld can only be removed this way.
/// </summary>
internal static class SavedCracks
{
    public const string LOG_TAG = "[BaseCracks]";

    /// <summary>
    ///     The cracks of <paramref name="bases" />, by base. With a <paramref name="filter" />, only the cracks whose own id or whose base's id starts with it (case ignored,
    ///     so the first 8 characters the list shows are enough).
    /// </summary>
    public static List<(BuildEntity Base, BaseLeakEntity Crack)> Find(IEnumerable<BuildEntity> bases, string? filter = null)
    {
        string? prefix = string.IsNullOrWhiteSpace(filter) ? null : filter.Trim();
        List<(BuildEntity, BaseLeakEntity)> found = [];
        foreach (BuildEntity buildEntity in bases)
        {
            bool baseMatches = prefix == null || StartsWith(buildEntity, prefix);
            foreach (BaseLeakEntity crack in buildEntity.ChildEntities.OfType<BaseLeakEntity>())
            {
                if (baseMatches || StartsWith(crack, prefix!))
                {
                    found.Add((buildEntity, crack));
                }
            }
        }
        return found;
    }

    public static string Describe(BuildEntity buildEntity, BaseLeakEntity crack)
    {
        string position = buildEntity.Transform == null ? "position unknown" : Invariant($"at {buildEntity.Transform.Position.X:F0} {buildEntity.Transform.Position.Y:F0} {buildEntity.Transform.Position.Z:F0}");
        NitroxInt3 cell = crack.RelativeCell;
        return Invariant($"crack {Short(crack)} on base {Short(buildEntity)} ({position}), cell {cell.X},{cell.Y},{cell.Z}, health {crack.Health:F0}");
    }

    private static bool StartsWith(Entity entity, string prefix) =>
        entity.Id != null && entity.Id.ToString().StartsWith(prefix, StringComparison.OrdinalIgnoreCase);

    private static string Short(Entity entity)
    {
        string id = entity.Id?.ToString() ?? "no id";
        return id.Length > 8 ? id[..8] : id;
    }
}

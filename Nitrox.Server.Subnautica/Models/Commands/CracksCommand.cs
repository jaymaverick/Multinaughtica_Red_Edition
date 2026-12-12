using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using Nitrox.Model.DataStructures.GameLogic;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Bases;
using Nitrox.Model.Subnautica.Packets;
using Nitrox.Server.Subnautica.Models.Commands.Core;
using Nitrox.Server.Subnautica.Models.GameLogic.Bases;
using Nitrox.Server.Subnautica.Models.GameLogic.Entities;

namespace Nitrox.Server.Subnautica.Models.Commands;

/// <summary>
///     Lists the cracks the server keeps for the bases (<c>/cracks</c>) and removes them (<c>/cracks clear</c>, optionally only those of one base or one crack, by the start of
///     its id). A removed crack leaves the save and every player's game heals the cell (the same <see cref="LeakRepaired" /> a weld sends).
/// </summary>
[RequiresPermission(Perms.ADMIN)]
internal sealed class CracksCommand(EntityRegistry entityRegistry, WorldEntityManager worldEntityManager, ILogger<CracksCommand> logger)
    : ICommandHandler, ICommandHandler<CracksCommand.CracksAction>, ICommandHandler<CracksCommand.CracksAction, string>
{
    private readonly EntityRegistry entityRegistry = entityRegistry;
    private readonly WorldEntityManager worldEntityManager = worldEntityManager;
    private readonly ILogger<CracksCommand> logger = logger;

    [Description("Lists the cracks saved on the bases")]
    public Task Execute(ICommandContext context) => Execute(context, CracksAction.LIST, "");

    [Description("Lists or removes all the cracks saved on the bases")]
    public Task Execute(ICommandContext context, [Description("list shows the cracks, clear removes them and heals them for every player")] CracksAction action) => Execute(context, action, "");

    [Description("Lists or removes the cracks saved on the bases")]
    public async Task Execute(ICommandContext context,
                              [Description("list shows the cracks, clear removes them and heals them for every player")] CracksAction action,
                              [Description("only the cracks whose id or base id starts with this (the first 8 characters the list shows)")] string filter)
    {
        List<(BuildEntity Base, BaseLeakEntity Crack)> cracks = SavedCracks.Find(entityRegistry.GetEntities<BuildEntity>(), filter);
        string scope = string.IsNullOrWhiteSpace(filter) ? "" : $" matching '{filter.Trim()}'";
        if (cracks.Count == 0)
        {
            await context.ReplyAsync($"No saved cracks{scope}");
            return;
        }

        switch (action)
        {
            case CracksAction.LIST:
                await context.ReplyAsync(string.Join("\n", cracks.Select(found => SavedCracks.Describe(found.Base, found.Crack)).Prepend($"{cracks.Count} saved cracks{scope}:")));
                break;
            case CracksAction.CLEAR:
                int removed = 0;
                foreach ((BuildEntity buildEntity, BaseLeakEntity crack) in cracks)
                {
                    string description = SavedCracks.Describe(buildEntity, crack);
                    if (!worldEntityManager.TryDestroyEntity(crack.Id, out _))
                    {
                        logger.ZLogWarning($"{SavedCracks.LOG_TAG} /cracks clear by {context.OriginName}: {description} was not in the registry, left as it is");
                        continue;
                    }
                    removed++;
                    logger.ZLogInformation($"{SavedCracks.LOG_TAG} /cracks clear by {context.OriginName}: {description} removed from the save");
                    await context.SendToAllAsync(new LeakRepaired(buildEntity.Id, crack.Id, crack.RelativeCell));
                }
                await context.ReplyAsync($"Removed {removed} of {cracks.Count} saved cracks{scope}");
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(action), action, null);
        }
    }

    public enum CracksAction
    {
        LIST,
        CLEAR
    }
}

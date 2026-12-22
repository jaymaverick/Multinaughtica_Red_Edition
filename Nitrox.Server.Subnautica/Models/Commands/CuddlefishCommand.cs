using System.ComponentModel;
using System.Linq;
using Nitrox.Model.DataStructures.GameLogic;
using Nitrox.Server.Subnautica.Models.Commands.Core;
using Nitrox.Server.Subnautica.Models.GameLogic;

namespace Nitrox.Server.Subnautica.Models.Commands;

[RequiresPermission(Perms.MODERATOR)]
internal sealed class CuddlefishCommand(CuteFishOwners cuteFishOwners, PlayerManager playerManager) : ICommandHandler<string>
{
    private readonly CuteFishOwners cuteFishOwners = cuteFishOwners;
    private readonly PlayerManager playerManager = playerManager;

    [Description("Makes a player the owner of every released Cuddlefish")]
    public async Task Execute(ICommandContext context, [Description("Name of the new owner, who may be offline")] string playerName)
    {
        Player? newOwner = playerManager.GetAllPlayers().FirstOrDefault(player => player.Name.Equals(playerName, StringComparison.OrdinalIgnoreCase));
        if (newOwner == null)
        {
            await context.ReplyAsync($"No player named '{playerName}' has played in this world");
            return;
        }

        int count = cuteFishOwners.GiveAllTo(newOwner.Name);
        await context.ReplyAsync(count > 0 ? $"{newOwner.Name} is the owner of {count} Cuddlefish now" : "There is no released Cuddlefish with an owner in this world");
    }
}

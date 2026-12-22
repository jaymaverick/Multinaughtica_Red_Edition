using Nitrox.Model.Subnautica.DataStructures.GameLogic;
using Nitrox.Server.Subnautica.Models.GameLogic;
using Nitrox.Server.Subnautica.Models.GameLogic.Entities;
using Nitrox.Server.Subnautica.Models.Packets.Core;

namespace Nitrox.Server.Subnautica.Models.Packets.Processors;

internal sealed class CuteFishFollowChangedProcessor(CuteFishOwners cuteFishOwners, EntityRegistry entityRegistry) : IAuthPacketProcessor<CuteFishFollowChanged>
{
    private readonly CuteFishOwners cuteFishOwners = cuteFishOwners;
    private readonly EntityRegistry entityRegistry = entityRegistry;

    public async Task Process(AuthProcessorContext context, CuteFishFollowChanged packet)
    {
        if (packet.Id != null && entityRegistry.TryGetEntityById(packet.Id, out Entity? entity) && cuteFishOwners.TrySetFollow(entity, context.Sender, !string.IsNullOrEmpty(packet.Follower), out string follower))
        {
            await context.SendToOthersAsync(new CuteFishFollowChanged(packet.Id, follower));
        }
    }
}

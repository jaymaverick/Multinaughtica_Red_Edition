using Nitrox.Server.Subnautica.Models.GameLogic.Bases;
using Nitrox.Server.Subnautica.Models.Packets.Core;

namespace Nitrox.Server.Subnautica.Models.Packets.Processors;

internal sealed class PieceDeconstructedProcessor(BuildingManager buildingManager) : BuildingProcessor<PieceDeconstructed>(buildingManager)
{
    public override async Task Process(AuthProcessorContext context, PieceDeconstructed packet)
    {
        if (BuildingManager.ReplacePieceByGhost(context.Sender, packet, out _, out int operationId))
        {
            packet.BaseData = null;
            await SendToOtherPlayersWithOperationIdAsync(context, packet, operationId);
            // The cracks and water of the removed piece have no piece under them any more: a later piece in the same cell would get them back
            await BuildingManager.RemoveLeftoversAsync(packet.BaseId, $"{context.Sender.Name} deconstructed piece {packet.PieceId}");
        }
    }
}

using Nitrox.Model.Subnautica.Packets;
using Nitrox.Server.Subnautica.Models.GameLogic;
using Nitrox.Server.Subnautica.Models.Packets.Core;

namespace Nitrox.Server.Subnautica.Models.Packets.Processors;

/// <summary>
///     Where the pilot of a Cyclops' Scout Drone has it now, and its lights (<see cref="CyclopsDronePose" />): passed on to the others, from the pilot of a drone that flies only (<see cref="CyclopsDroneArbiter.IsFlying" />),
///     so a client cannot move the copy of a drone it does not fly or one that ended. Not logged: a few times a second.
/// </summary>
internal sealed class CyclopsDronePoseProcessor(CyclopsDroneArbiter arbiter) : IAuthPacketProcessor<CyclopsDronePose>
{
    private readonly CyclopsDroneArbiter arbiter = arbiter;

    public async Task Process(AuthProcessorContext context, CyclopsDronePose packet)
    {
        if (packet.CyclopsId == null || !IsFinite(packet.Position.X) || !IsFinite(packet.Position.Y) || !IsFinite(packet.Position.Z))
        {
            return;
        }
        if (arbiter.IsFlying(context.Sender.SessionId, packet.CyclopsId))
        {
            await context.SendToOthersAsync(packet);
        }
    }

    private static bool IsFinite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
}

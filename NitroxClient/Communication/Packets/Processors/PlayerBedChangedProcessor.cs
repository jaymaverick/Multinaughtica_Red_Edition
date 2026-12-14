using Nitrox.Model.Subnautica.Packets;
using NitroxClient.Communication.Packets.Processors.Core;
using NitroxClient.GameLogic;

namespace NitroxClient.Communication.Packets.Processors;

internal sealed class PlayerBedChangedProcessor(SleepManager sleepManager) : IClientPacketProcessor<PlayerBedChanged>
{
    private readonly SleepManager sleepManager = sleepManager;

    public Task Process(ClientProcessorContext context, PlayerBedChanged packet)
    {
        sleepManager.OnRemoteBedChanged(packet);
        return Task.CompletedTask;
    }
}

using System;
using System.Collections.Generic;
using Nitrox.Model.Core;
using Nitrox.Model.DataStructures;
using Nitrox.Model.DataStructures.Unity;
using Nitrox.Model.Packets;

namespace Nitrox.Model.Subnautica.Packets;

/// <summary>
///     Server to the other players: a player lies down in a bed (<see cref="BedId" /> set, with the pose of <see cref="BedEnter" />) or got up / left the game (<see cref="BedId" /> empty).
///     After a skipped night (<see cref="SleepComplete" />) every sleeper gets up without this packet.
/// </summary>
[Serializable]
public class PlayerBedChanged : Packet
{
    public SessionId SessionId { get; }
    public Optional<NitroxId> BedId { get; }
    public BedSide Side { get; }
    public NitroxVector3 LocalPosition { get; }
    public NitroxQuaternion LocalRotation { get; }
    public List<string> AnimatorBools { get; }
    public List<int> AnimatorStates { get; }
    public List<float> AnimatorTimes { get; }

    public PlayerBedChanged(SessionId sessionId, Optional<NitroxId> bedId, BedSide side, NitroxVector3 localPosition, NitroxQuaternion localRotation, List<string> animatorBools,
                            List<int> animatorStates, List<float> animatorTimes)
    {
        SessionId = sessionId;
        BedId = bedId;
        Side = side;
        LocalPosition = localPosition;
        LocalRotation = localRotation;
        AnimatorBools = animatorBools;
        AnimatorStates = animatorStates;
        AnimatorTimes = animatorTimes;
    }

    public static PlayerBedChanged GotUp(SessionId sessionId) => new(sessionId, Optional.Empty, BedSide.LEFT, NitroxVector3.Zero, NitroxQuaternion.Identity, [], [], []);

    public static PlayerBedChanged LayDown(SessionId sessionId, BedEnter enter) =>
        new(sessionId, enter.BedId, enter.Side, enter.LocalPosition, enter.LocalRotation, enter.AnimatorBools, enter.AnimatorStates, enter.AnimatorTimes);
}

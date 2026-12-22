using System;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Packets;

namespace Nitrox.Model.Subnautica.Packets;

/// <summary>
/// A player starts or stops playing with a Cuddlefish. The fish stays where it is in every game meanwhile.
/// </summary>
[Serializable]
public class CuteFishPlayChanged : Packet
{
    public NitroxId Id { get; }
    public bool Playing { get; }

    public CuteFishPlayChanged(NitroxId id, bool playing)
    {
        Id = id;
        Playing = playing;
    }
}

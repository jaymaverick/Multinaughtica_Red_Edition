using System;
using System.Runtime.Serialization;
using BinaryPack.Attributes;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Bases;

namespace Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;

/// <summary>
///     The state of one bulkhead door. The doors of a base have no id of their own, so an update names the base and <see cref="Face" /> says which of its doors is meant.
///     The server does not keep it as the metadata of the base (that is its water, <see cref="BaseFloodMetadata" />) but in the faces of <see cref="BaseData" />, where the game keeps it too.
/// </summary>
[Serializable]
[DataContract]
public class BulkheadDoorMetadata : EntityMetadata
{
    [DataMember(Order = 1)]
    public bool Opened { get; }

    /// <summary>
    ///     The face of the base that the door is on, with its cell relative to the anchor of the base (that stays the same when the base grows). Null for a door that is not part of a
    ///     base, and in saves made before the doors of a base were told apart.
    /// </summary>
    [DataMember(Order = 2)]
    public NitroxBaseFace? Face { get; }

    [IgnoreConstructor]
    protected BulkheadDoorMetadata()
    {
        //Constructor for serialization. Has to be "protected" for json serialization.
    }

    public BulkheadDoorMetadata(bool opened, NitroxBaseFace? face = null)
    {
        Opened = opened;
        Face = face;
    }

    public override string ToString()
    {
        return $"[{nameof(BulkheadDoorMetadata)} Opened: {Opened}, Face: {Face}]";
    }
}

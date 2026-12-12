using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.Serialization;
using BinaryPack.Attributes;
using Nitrox.Model.DataStructures.Unity;

namespace Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;

/// <summary>
/// What a scanner room scans for (the resource type picked on its screen), and where the cameras of its docks are.
/// <para>
/// Every client makes its own copy of the two dock cameras of a room (they are not entities). <see cref="Cameras" /> is what keeps those copies in the same place: a camera that a player
/// left out in the water, or flew back into its dock, is stored here by the server (<c>MapRoomCameraMoved</c>) and put there on every client and after every restart. A dock that has no
/// entry has its camera in it, as the game makes it. Only the server changes <see cref="Cameras" />: a client's report of the scan target carries none and the server keeps its own
/// (<see cref="KeepCameras" />).
/// </para>
/// </summary>
[Serializable]
[DataContract]
public class MapRoomMetadata : EntityMetadata
{
    /// <summary>A scanner room has two docks; a few more are allowed so that a different layout would not be refused.</summary>
    public const int MAX_DOCKS = 4;

    [DataMember(Order = 1)]
    public NitroxTechType TypeToScan { get; }

    [DataMember(Order = 2)]
    public List<CameraState> Cameras { get; } = [];

    [IgnoreConstructor]
    protected MapRoomMetadata()
    {
        // Constructor for serialization. Has to be "protected" for json serialization.
    }

    /// <remarks>
    /// The only public constructor, on purpose: the save's JSON serializer fills the get-only properties through it, matching its parameters by name. With a second public constructor it
    /// fell back to the protected one and every room lost its scan target on load (live test of 2026-12-12).
    /// </remarks>
    public MapRoomMetadata(NitroxTechType typeToScan, List<CameraState>? cameras = null)
    {
        TypeToScan = typeToScan;
        Cameras = cameras ?? [];
    }

    public static bool IsValidDock(int dock) => dock >= 0 && dock < MAX_DOCKS;

    /// <summary>
    /// A client reported the scan target: it is taken, the cameras stay as the server has them (the report has none, or an old view of them).
    /// </summary>
    public static MapRoomMetadata KeepCameras(MapRoomMetadata? current, MapRoomMetadata? reported)
    {
        return new MapRoomMetadata(reported?.TypeToScan, CopyOf(current));
    }

    /// <summary>
    /// The camera of <paramref name="state" />'s dock moved: its entry replaces the old one of that dock, the scan target and the other docks stay as they are.
    /// </summary>
    public static MapRoomMetadata WithCamera(MapRoomMetadata? current, CameraState state)
    {
        List<CameraState> cameras = CopyOf(current).Where(camera => camera.Dock != state.Dock).ToList();
        cameras.Add(state);
        cameras.Sort((left, right) => left.Dock.CompareTo(right.Dock));
        return new MapRoomMetadata(current?.TypeToScan, cameras);
    }

    private static List<CameraState> CopyOf(MapRoomMetadata? metadata)
    {
        return metadata?.Cameras == null ? [] : metadata.Cameras.Where(camera => camera != null).ToList();
    }

    public override string ToString()
    {
        return $"[MapRoomMetadata TypeToScan: {TypeToScan}, Cameras: {string.Join(", ", Cameras ?? [])}]";
    }

    /// <summary>
    /// Where the camera of one dock of the room is: in its dock, or out at a position. The dock is the index of the dock in the room, in the order <c>ScannerRoomCameraRules.OrderDocks</c> gives
    /// (every client builds the same room, so every client has the same order).
    /// </summary>
    [Serializable]
    [DataContract]
    public class CameraState
    {
        [DataMember(Order = 1)]
        public int Dock { get; }

        [DataMember(Order = 2)]
        public bool Docked { get; }

        [DataMember(Order = 3)]
        public NitroxVector3 Position { get; }

        [DataMember(Order = 4)]
        public NitroxQuaternion Rotation { get; }

        /// <summary>Whether the camera's lights were on when it was let go (the game leaves them as the pilot had them).</summary>
        [DataMember(Order = 5)]
        public bool LightsOn { get; }

        [IgnoreConstructor]
        protected CameraState()
        {
            // Constructor for serialization. Has to be "protected" for json serialization.
        }

        public CameraState(int dock, bool docked, NitroxVector3 position, NitroxQuaternion rotation, bool lightsOn = false)
        {
            Dock = dock;
            Docked = docked;
            Position = position;
            Rotation = rotation;
            LightsOn = lightsOn;
        }

        public override string ToString()
        {
            string lights = LightsOn ? ", lights on" : "";
            return Docked ? $"[dock {Dock}: in the dock{lights}]" : $"[dock {Dock}: out at {Position}{lights}]";
        }
    }
}

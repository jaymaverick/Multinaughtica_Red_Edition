using System;
using Nitrox.Model.Core;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Packets;

namespace Nitrox.Model.Subnautica.Packets;

/// <summary>What a <see cref="MapRoomCameraPilot" /> says.</summary>
public enum MapRoomCameraPilotMessage : byte
{
    /// <summary>Not a message: a field that was never filled in or a garbled packet. The server drops it.</summary>
    Unknown = 0,

    /// <summary>Client to server: I took control of this dock camera.</summary>
    Take = 1,

    /// <summary>Client to server: I let go of it.</summary>
    Release = 2,

    /// <summary>Server to everybody (the pilot included): this player flies the camera now. Also what a player who joins is told, once for each camera that is flown.</summary>
    Flown = 3,

    /// <summary>Server to everybody (the pilot included): nobody flies the camera any more.</summary>
    Released = 4,

    /// <summary>Server to the player who asked: somebody else flies this camera (the session and the name are theirs).</summary>
    Refused = 5
}

/// <summary>
/// Who flies the camera of a scanner room's dock (shared cameras, step 2): one player at a time, the first to take control wins. The server keeps the pilots (<c>ScannerRoomCameraPilots</c>) and tells
/// everybody, so that no other screen can fly that camera and every other client follows its flight (<see cref="MapRoomCameraPose" />). The pilot's session and name are the server's own (taken from the
/// connection), whatever a client wrote in them. Not saved with the world.
/// </summary>
[Serializable]
public class MapRoomCameraPilot : Packet
{
    public MapRoomCameraPilotMessage Message { get; }

    public NitroxId RoomId { get; }

    public int Dock { get; }

    /// <summary>The pilot. A client leaves it empty; the server fills it in.</summary>
    public SessionId SessionId { get; }

    /// <summary>The pilot's name, as the server knows it (empty in a request).</summary>
    public string PlayerName { get; }

    public MapRoomCameraPilot(MapRoomCameraPilotMessage message, NitroxId roomId, int dock, SessionId sessionId, string playerName)
    {
        Message = message;
        RoomId = roomId;
        Dock = dock;
        SessionId = sessionId;
        PlayerName = playerName ?? string.Empty;
    }

    public static MapRoomCameraPilot Take(NitroxId roomId, int dock) => new(MapRoomCameraPilotMessage.Take, roomId, dock, default, string.Empty);

    public static MapRoomCameraPilot Release(NitroxId roomId, int dock) => new(MapRoomCameraPilotMessage.Release, roomId, dock, default, string.Empty);
}

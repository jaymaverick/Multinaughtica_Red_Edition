using System;
using Nitrox.Model.Core;
using Nitrox.Model.MultiplayerSession;
using Nitrox.Model.Packets;
using Nitrox.Model.Subnautica.DataStructures.GameLogic;

namespace Nitrox.Model.Subnautica.Packets;

[Serializable]
public sealed class MultiplayerSessionReservation(
    SessionId sessionId,
    MultiplayerSessionReservationState reservationState = MultiplayerSessionReservationState.RESERVED,
    string? rejectionReason = null,
    int storageWidth = StorageSizeRules.DEFAULT_WIDTH,
    int storageHeight = StorageSizeRules.DEFAULT_HEIGHT)
    : Packet
{
    /// <summary>
    ///     Gets the session id of the player.
    /// </summary>
    public SessionId SessionId { get; } = sessionId;

    public MultiplayerSessionReservationState ReservationState { get; } = reservationState;

    /// <summary>
    ///     Optional human-readable detail shown to the player on top of the generic <see cref="ReservationState" />
    ///     description, e.g. the reason and expiry of a ban. <see langword="null" /> when there is nothing to add.
    /// </summary>
    public string? RejectionReason { get; } = rejectionReason;

    /// <summary>
    ///     The size of the large storage grid on this server (docs/coop/LARGE_STORAGE.md, the server's options <c>StorageWidth</c> and <c>StorageHeight</c>). Sent with the reservation because it
    ///     arrives in the main menu, before the game makes the player's inventory and the first lockers; the client uses it instead of its own <c>storage.cfg</c> while it is connected.
    /// </summary>
    public int StorageWidth { get; } = storageWidth;

    /// <inheritdoc cref="StorageWidth" />
    public int StorageHeight { get; } = storageHeight;
}

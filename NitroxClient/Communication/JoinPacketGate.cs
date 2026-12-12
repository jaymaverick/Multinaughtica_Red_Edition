using System;
using System.Collections.Generic;
using Nitrox.Model.Packets;
using Nitrox.Model.Subnautica.Packets;

namespace NitroxClient.Communication;

/// <summary>
///     Holds back the packets about world objects that a joining client cannot have yet.
/// </summary>
/// <remarks>
///     The server sends its broadcasts to every open session, also to a player who is still in the join queue or still running the initial sync. Such a packet names a base, a
///     vehicle or a door that this client has not spawned, and its processor failed ("Game object required from id", 2026-12-12: SubRootChanged, VehicleUndocking during a 37 s join).
///     <list type="bullet">
///         <item>Before the world snapshot (<see cref="InitialPlayerSync" />) arrives, these packets are dropped: the server built the snapshot after it handled them, so their result is in it.</item>
///         <item>While the initial sync runs, the packets that change state are newer than the snapshot: they are kept in order and handed back once the sync is completed.
///         The ones that only play an effect (a sound, a grappling hook) are dropped.</item>
///         <item>Every other packet goes through at once, among them the SpawnEntities that the initial sync waits for.</item>
///     </list>
/// </remarks>
public sealed class JoinPacketGate
{
    /// <summary>
    ///     A sync that is far beyond the usual few seconds should not make the queue grow without end: past this many, the oldest packets are dropped.
    /// </summary>
    public const int MAX_DEFERRED = 4096;

    /// <summary>
    ///     Packets that change the state of a world object: kept while the initial sync runs.
    /// </summary>
    private static readonly HashSet<Type> deferredTypes =
    [
        typeof(SubRootChanged),
        typeof(VehicleDocking),
        typeof(VehicleUndocking),
        typeof(EntityReparented),
        typeof(OpenableStateChanged),
        typeof(DeconstructionBegin),
        typeof(WeldAction),
        typeof(EscapePodChanged),
        typeof(MedicalCabinetClicked),
        // A vehicle's lights, health, name and colours (and the metadata of every other object): the vehicles of the snapshot are spawned late in the sync (GlobalRootInitialSyncProcessor), and an update
        // that came before that found no object and was lost. 2026-12-13: a player turned the Seamoth lights off while the other one joined, who saw them on until the next switch
        typeof(EntityMetadataUpdate),
        // Who sits in a vehicle: the snapshot names the drivers of the moment it was built (RestoreDrivers), a player who gets in or out during the sync is news
        typeof(VehicleOnPilotModeChanged)
    ];

    /// <summary>
    ///     Packets that only play an effect on a world object: dropped during the whole join, playing them late would be wrong.
    /// </summary>
    private static readonly HashSet<Type> droppedTypes =
    [
        typeof(GrapplingHookMovement),
        typeof(FMODAssetPacket),
        typeof(FMODCustomEmitterPacket),
        typeof(FMODCustomLoopingEmitterPacket),
        typeof(FMODEventInstancePacket),
        typeof(FMODStudioEmitterPacket)
    ];

    private readonly Queue<Packet> deferred = new();
    private int droppedBeforeSnapshot;
    private int droppedEffects;
    private int droppedOverflow;
    private bool replayDone;

    public enum Decision
    {
        /// <summary>Process the packet now.</summary>
        Process,
        /// <summary>The packet is kept and will come back from <see cref="TakeDeferred" />.</summary>
        Deferred,
        /// <summary>The packet is not processed.</summary>
        Dropped
    }

    /// <summary>True once the world snapshot of this join has arrived.</summary>
    public bool SnapshotReceived { get; private set; }

    public int DeferredCount => deferred.Count;

    /// <summary>True once the snapshot arrived and until <see cref="TakeDeferred" /> handed back what was kept during the initial sync.</summary>
    public bool ReplayPending => SnapshotReceived && !replayDone;

    /// <summary>
    ///     A new join begins: nothing of an earlier session is kept.
    /// </summary>
    public void Reset()
    {
        SnapshotReceived = false;
        replayDone = false;
        deferred.Clear();
        droppedBeforeSnapshot = 0;
        droppedEffects = 0;
        droppedOverflow = 0;
    }

    /// <summary>
    ///     The world snapshot arrived: from now on the state packets are newer than what this client will spawn.
    /// </summary>
    public void OnSnapshotReceived()
    {
        if (droppedBeforeSnapshot > 0 || droppedEffects > 0)
        {
            Log.Info($"[{nameof(JoinPacketGate)}] {droppedBeforeSnapshot} world packets that came before the world snapshot were left out (the snapshot has their result), {droppedEffects} sound or effect packets too");
        }
        SnapshotReceived = true;
        replayDone = false;
        deferred.Clear();
        droppedBeforeSnapshot = 0;
        droppedEffects = 0;
        droppedOverflow = 0;
    }

    /// <summary>
    ///     Decides what to do with a packet that arrived.
    /// </summary>
    /// <param name="packet">The packet.</param>
    /// <param name="joinCompleted">True if the initial sync is completed: every packet is processed.</param>
    public Decision Admit(Packet packet, bool joinCompleted)
    {
        if (joinCompleted)
        {
            return Decision.Process;
        }

        Type type = packet.GetType();
        if (droppedTypes.Contains(type))
        {
            droppedEffects++;
            return Decision.Dropped;
        }
        if (!deferredTypes.Contains(type))
        {
            return Decision.Process;
        }
        if (!SnapshotReceived)
        {
            droppedBeforeSnapshot++;
            return Decision.Dropped;
        }

        if (deferred.Count >= MAX_DEFERRED)
        {
            deferred.Dequeue();
            if (droppedOverflow++ == 0)
            {
                Log.Warn($"[{nameof(JoinPacketGate)}] more than {MAX_DEFERRED} world packets are waiting for the end of the initial sync, the oldest are dropped");
            }
        }
        deferred.Enqueue(packet);
        return Decision.Deferred;
    }

    /// <summary>
    ///     Hands back the packets kept during the initial sync, in the order they arrived, and empties the queue. Call it once the sync is completed, before the next packet.
    /// </summary>
    public List<Packet> TakeDeferred()
    {
        List<Packet> packets = new(deferred);
        deferred.Clear();
        if (packets.Count > 0 || droppedEffects > 0)
        {
            Log.Info($"[{nameof(JoinPacketGate)}] the initial sync is completed: {packets.Count} world packets that came during it are processed now{DescribeTypes(packets)}, {droppedEffects} sound or effect packets were left out");
        }
        droppedEffects = 0;
        droppedOverflow = 0;
        replayDone = true;
        return packets;
    }

    /// <summary>How many of each kind, such as " (EntityMetadataUpdate 2, VehicleOnPilotModeChanged 1)", or nothing for no packets.</summary>
    internal static string DescribeTypes(List<Packet> packets)
    {
        if (packets.Count == 0)
        {
            return "";
        }
        SortedDictionary<string, int> counts = new(StringComparer.Ordinal);
        foreach (Packet packet in packets)
        {
            string name = packet.GetType().Name;
            counts[name] = counts.TryGetValue(name, out int count) ? count + 1 : 1;
        }
        List<string> parts = new(counts.Count);
        foreach (KeyValuePair<string, int> entry in counts)
        {
            parts.Add($"{entry.Key} {entry.Value}");
        }
        return $" ({string.Join(", ", parts)})";
    }
}

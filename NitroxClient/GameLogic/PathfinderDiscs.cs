using System.Collections;
using System.Collections.Generic;
using Nitrox.Model.Core;
using Nitrox.Model.DataStructures;
using Nitrox.Model.DataStructures.Unity;
using Nitrox.Model.Subnautica.DataStructures.GameLogic;
using Nitrox.Model.Subnautica.Packets;
using NitroxClient.Communication.Abstract;
using NitroxClient.MonoBehaviours;
using UnityEngine;
using UWE;

namespace NitroxClient.GameLogic;

/// <summary>
/// The shared discs of the Pathfinder Tool (the game's <c>DiveReel</c>, docs/coop/PATHFINDER.md). In the game, a thrown disc is a local object of the tool that only the thrower sees. Here every client keeps the
/// discs of every tool by the tool's id, as the server told it:
/// <list type="bullet">
///     <item>The thrower's own discs are the game's own (made by <c>DiveReel.CreateNewNode</c>); this class tells the server about each throw, where the disc came to rest and a reset.</item>
///     <item>The discs of the others are copies made from the game's own disc prefab, thrown with the same push, moved to the resting place when the thrower reports it, and made to blink like the game's.</item>
///     <item>When the local player holds a tool whose discs this client knows as copies (they joined, or took a tool that another player used), the copies are handed to the tool (<see cref="AdoptIfPending" />):
///     the tool then counts them, blinks them and takes them back like its own.</item>
/// </list>
/// </summary>
public static class PathfinderDiscs
{
    private const string LOG_TAG = "[Pathfinder]";

    private sealed class Disc
    {
        public NitroxId Id;
        public Vector3 Position;
        public Quaternion Rotation;
        public Vector3 ThrowDirection;
        public bool First;
        public bool Settled;

        /// <summary>The disc in the scene; null until it is made (the prefab loads first) and after it is gone.</summary>
        public GameObject Node;
    }

    private sealed class ReelDiscs
    {
        public readonly List<Disc> Discs = [];

        /// <summary>The discs are held by the local player's tool (thrown with it, or handed to it); the tool blinks them and takes them back.</summary>
        public bool LocalOwned;
    }

    private static readonly Dictionary<NitroxId, ReelDiscs> byReel = [];

    /// <summary>Tools whose discs are copies that the local player's tool should take over when the player holds it.</summary>
    private static readonly HashSet<NitroxId> pendingAdoption = [];

    private static GameObject nodePrefab;
    private static bool loadingPrefab;
    private static bool subscribed;

    /// <summary>Counts the sessions, so that the coroutines of an old one stop.</summary>
    private static int generation;

    private static bool blinking;

    private static void EnsureSubscribed()
    {
        if (subscribed)
        {
            return;
        }
        subscribed = true;
        Multiplayer.OnAfterMultiplayerEnd += Reset;
    }

    /// <summary>Nothing of this session may be left over for the next one.</summary>
    public static void Reset()
    {
        foreach (ReelDiscs reel in byReel.Values)
        {
            foreach (Disc disc in reel.Discs)
            {
                if (disc.Node)
                {
                    UnityEngine.Object.Destroy(disc.Node);
                }
            }
        }
        byReel.Clear();
        pendingAdoption.Clear();
        generation++;
        blinking = false;
    }

    // ---- the local player

    /// <summary>The local player threw a disc with <paramref name="reel" /> (after <c>DiveReel.CreateNewNode</c>): the server and the others are told, and where it rests is reported a little later.</summary>
    public static void OnLocalThrow(DiveReel reel, NitroxId reelId, GameObject node, Vector3 createPos, bool isFirst, Vector3 throwDirection)
    {
        EnsureSubscribed();
        ReelDiscs discs = GetOrAdd(reelId);
        if (!discs.LocalOwned)
        {
            discs.Discs.RemoveAll(existing => !existing.Node);
            if (discs.Discs.Count > 0)
            {
                // Copies that the tool had not taken over yet (it was thrown with in the frame it was drawn): they are the tool's from now on, and the new disc comes after them
                GameObject previous = discs.Discs[discs.Discs.Count - 1].Node;
                Adopt(reel, reelId, discs);
                reel.nodes.Add(node.GetComponent<DiveReelNode>());
                reel.nodePositions.Add(createPos);
                reel.lastNodeTransform = node.transform;
                reel.lastNodePos = createPos;
                if (node.TryGetComponent(out DiveReelNode component))
                {
                    component.firstArrow = false;
                    component.previousArrowPos = previous.transform;
                }
                isFirst = false;
            }
            discs.LocalOwned = true;
            pendingAdoption.Remove(reelId);
        }
        Disc disc = new()
        {
            Id = new NitroxId(),
            Position = createPos,
            Rotation = node.transform.rotation,
            ThrowDirection = throwDirection.normalized,
            First = isFirst,
            Node = node
        };
        discs.Discs.Add(disc);
        Log.Info($"{LOG_TAG} threw disc {discs.Discs.Count} of {reelId} at {createPos}");
        Send(new PathfinderDiscChanged(PathfinderDiscChange.Placed, reelId, disc.Id, createPos.ToDto(), disc.Rotation.ToDto(), disc.ThrowDirection.ToDto(), isFirst, string.Empty));
        CoroutineHost.StartCoroutine(ReportRestingPlace(reelId, disc, generation));
    }

    private static IEnumerator ReportRestingPlace(NitroxId reelId, Disc disc, int session)
    {
        yield return new WaitForSeconds(PathfinderDiscRules.SETTLE_SECONDS);
        if (session != generation || !disc.Node || !byReel.TryGetValue(reelId, out ReelDiscs discs) || !discs.Discs.Contains(disc))
        {
            yield break;
        }
        disc.Position = disc.Node.transform.position;
        disc.Settled = true;
        Send(new PathfinderDiscChanged(PathfinderDiscChange.Settled, reelId, disc.Id, disc.Position.ToDto(), disc.Rotation.ToDto(), NitroxVector3.Zero, false, string.Empty));
    }

    /// <summary>The local player takes the discs of <paramref name="reel" /> back (before <c>DiveReel.ResetNodes</c>, which takes the tool's own away): the server and the others are told.</summary>
    public static void OnLocalClear(DiveReel reel, NitroxId reelId)
    {
        EnsureSubscribed();
        pendingAdoption.Remove(reelId);
        if (byReel.TryGetValue(reelId, out ReelDiscs discs))
        {
            byReel.Remove(reelId);
            // Anything the tool does not have would stay behind: it goes the way of the tool's own
            int i = 0;
            foreach (Disc disc in discs.Discs)
            {
                if (disc.Node && !reel.nodes.Contains(disc.Node.GetComponent<DiveReelNode>()))
                {
                    DestroyNode(disc.Node, i * 0.2f);
                }
                i++;
            }
        }
        Log.Info($"{LOG_TAG} took back the discs of {reelId}");
        Send(new PathfinderDiscChanged(PathfinderDiscChange.Cleared, reelId, new NitroxId(), NitroxVector3.Zero, NitroxQuaternion.Identity, NitroxVector3.Zero, false, string.Empty));
    }

    /// <summary>
    /// The local player holds <paramref name="reel" /> (every frame, from <c>DiveReel.UpdateEquipped</c>): if this client knows discs of that tool as copies, the tool takes them over, so that it counts them
    /// towards its 20, blinks them and takes them back with the alt tool key. Cheap when there is nothing to take over.
    /// </summary>
    public static void AdoptIfPending(DiveReel reel)
    {
        if (pendingAdoption.Count == 0 || !reel.TryGetNitroxId(out NitroxId reelId) || !pendingAdoption.Contains(reelId))
        {
            return;
        }
        if (!byReel.TryGetValue(reelId, out ReelDiscs discs))
        {
            pendingAdoption.Remove(reelId);
            return;
        }
        // Wait until every copy is in the scene (the disc prefab loads once per session)
        foreach (Disc disc in discs.Discs)
        {
            if (!disc.Node)
            {
                return;
            }
        }
        Adopt(reel, reelId, discs);
    }

    private static void Adopt(DiveReel reel, NitroxId reelId, ReelDiscs discs)
    {
        pendingAdoption.Remove(reelId);
        discs.LocalOwned = true;
        reel.nodes.Clear();
        if (reel.nodePositions == null)
        {
            reel.nodePositions = [];
        }
        reel.nodePositions.Clear();
        reel.lastNodeTransform = null;
        discs.Discs.RemoveAll(disc => !disc.Node);
        foreach (Disc disc in discs.Discs)
        {
            reel.nodes.Add(disc.Node.GetComponent<DiveReelNode>());
            reel.nodePositions.Add(disc.Position);
            reel.lastNodeTransform = disc.Node.transform;
            reel.lastNodePos = disc.Position;
        }
        if (discs.Discs.Count > 0)
        {
            reel.SetDiveReelOutOfAmmoAnimator(reel.nodes.Count >= reel.maxNodes);
            Log.Info($"{LOG_TAG} the held tool {reelId} took over its {discs.Discs.Count} discs");
        }
    }

    /// <summary>The local player's tool lets go of the discs that another player now throws with (the tool changed hands).</summary>
    private static void ReleaseLocal(NitroxId reelId, ReelDiscs discs)
    {
        discs.LocalOwned = false;
        if (NitroxEntity.TryGetComponentFrom(reelId, out DiveReel reel) && reel)
        {
            reel.nodes.Clear();
            if (reel.nodePositions != null)
            {
                reel.nodePositions.Clear();
            }
            reel.lastNodeTransform = null;
        }
    }

    // ---- what the server says

    public static void OnPacket(PathfinderDiscChanged packet)
    {
        EnsureSubscribed();
        if (packet.ReelId == null)
        {
            return;
        }
        switch (packet.Change)
        {
            case PathfinderDiscChange.Placed:
                OnRemotePlaced(packet);
                break;
            case PathfinderDiscChange.Settled:
                OnRemoteSettled(packet);
                break;
            case PathfinderDiscChange.Cleared:
                OnRemoteCleared(packet);
                break;
        }
    }

    private static void OnRemotePlaced(PathfinderDiscChanged packet)
    {
        if (packet.DiscId == null)
        {
            return;
        }
        ReelDiscs discs = GetOrAdd(packet.ReelId);
        if (discs.Discs.Exists(existing => existing.Id.Equals(packet.DiscId)))
        {
            return;
        }
        if (discs.LocalOwned)
        {
            // Somebody else throws with this tool now: it is theirs, the discs become copies here
            ReleaseLocal(packet.ReelId, discs);
        }
        Vector3 throwDirection = packet.ThrowDirection.ToUnity();
        Disc disc = new()
        {
            Id = packet.DiscId,
            Position = packet.Position.ToUnity(),
            Rotation = packet.Rotation.ToUnity(),
            ThrowDirection = throwDirection,
            First = packet.First,
            // A disc sent without a push (to a player who joins) is already at rest
            Settled = throwDirection == Vector3.zero
        };
        discs.Discs.Add(disc);
        pendingAdoption.Add(packet.ReelId);
        if (!string.IsNullOrEmpty(packet.PlayerName) && !disc.Settled)
        {
            Log.Info($"{LOG_TAG} {packet.PlayerName} threw disc {discs.Discs.Count} of {packet.ReelId}");
        }
        MaterializeAll();
    }

    private static void OnRemoteSettled(PathfinderDiscChanged packet)
    {
        if (packet.DiscId == null || !byReel.TryGetValue(packet.ReelId, out ReelDiscs discs))
        {
            return;
        }
        Disc disc = discs.Discs.Find(existing => existing.Id.Equals(packet.DiscId));
        if (disc == null)
        {
            return;
        }
        disc.Position = packet.Position.ToUnity();
        disc.Settled = true;
        if (disc.Node)
        {
            disc.Node.transform.position = disc.Position;
            if (disc.Node.TryGetComponent(out Rigidbody body))
            {
                body.velocity = Vector3.zero;
            }
        }
    }

    private static void OnRemoteCleared(PathfinderDiscChanged packet)
    {
        pendingAdoption.Remove(packet.ReelId);
        if (!byReel.TryGetValue(packet.ReelId, out ReelDiscs discs))
        {
            return;
        }
        byReel.Remove(packet.ReelId);
        if (discs.LocalOwned && NitroxEntity.TryGetComponentFrom(packet.ReelId, out DiveReel reel) && reel)
        {
            reel.nodes.Clear();
            if (reel.nodePositions != null)
            {
                reel.nodePositions.Clear();
            }
            reel.lastNodeTransform = null;
            if (reel.usingPlayer == Player.main)
            {
                reel.SetDiveReelOutOfAmmoAnimator(false);
            }
        }
        int i = 0;
        foreach (Disc disc in discs.Discs)
        {
            if (disc.Node)
            {
                DestroyNode(disc.Node, i * 0.2f);
                i++;
            }
        }
        string who = string.IsNullOrEmpty(packet.PlayerName) ? "the server" : packet.PlayerName;
        Log.Info($"{LOG_TAG} {who} took back the {discs.Discs.Count} discs of {packet.ReelId}");
    }

    // ---- the copies

    private static void MaterializeAll()
    {
        if (!nodePrefab)
        {
            if (!loadingPrefab)
            {
                loadingPrefab = true;
                CoroutineHost.StartCoroutine(LoadPrefab());
            }
            return;
        }
        foreach (ReelDiscs discs in byReel.Values)
        {
            GameObject previous = null;
            foreach (Disc disc in discs.Discs)
            {
                if (!disc.Node)
                {
                    disc.Node = MakeCopy(disc, previous);
                }
                if (disc.Node)
                {
                    previous = disc.Node;
                }
            }
        }
        StartBlinking();
    }

    private static GameObject MakeCopy(Disc disc, GameObject previous)
    {
        GameObject node = UnityEngine.Object.Instantiate(nodePrefab, disc.Position, disc.Rotation);
        if (!node.TryGetComponent(out DiveReelNode component))
        {
            Log.Warn($"{LOG_TAG} the disc prefab has no DiveReelNode");
            return node;
        }
        component.firstArrow = disc.First;
        if (!disc.First && previous)
        {
            component.previousArrowPos = previous.transform;
        }
        if (!disc.Settled && disc.ThrowDirection != Vector3.zero && component.rb)
        {
            component.rb.AddForce(disc.ThrowDirection * PathfinderDiscRules.THROW_FORCE);
        }
        return node;
    }

    private static IEnumerator LoadPrefab()
    {
        int session = generation;
        CoroutineTask<GameObject> task = CraftData.GetPrefabForTechTypeAsync(TechType.DiveReel, false);
        yield return task;
        loadingPrefab = false;
        GameObject prefab = task.GetResult();
        if (!prefab || !prefab.TryGetComponent(out DiveReel reel) || !reel.nodePrefab)
        {
            Log.Error($"{LOG_TAG} could not load the disc of the Pathfinder Tool; the others' discs are not shown");
            yield break;
        }
        nodePrefab = reel.nodePrefab;
        if (session == generation)
        {
            MaterializeAll();
        }
    }

    /// <summary>The copies blink like the tool's own discs (<c>DiveReel.ProcBlink</c>): one after the other, every <see cref="PathfinderDiscRules.BLINK_SECONDS" />.</summary>
    private static void StartBlinking()
    {
        if (blinking)
        {
            return;
        }
        blinking = true;
        CoroutineHost.StartCoroutine(Blink(generation));
    }

    private static IEnumerator Blink(int session)
    {
        WaitForSeconds wait = new(PathfinderDiscRules.BLINK_SECONDS);
        while (session == generation)
        {
            foreach (ReelDiscs discs in byReel.Values)
            {
                if (discs.LocalOwned)
                {
                    continue;
                }
                int i = 0;
                foreach (Disc disc in discs.Discs)
                {
                    if (disc.Node && disc.Node.TryGetComponent(out DiveReelNode node))
                    {
                        node.Blink(i / 2f);
                    }
                    i++;
                }
            }
            yield return wait;
        }
    }

    // ---- helpers

    private static ReelDiscs GetOrAdd(NitroxId reelId)
    {
        if (!byReel.TryGetValue(reelId, out ReelDiscs discs))
        {
            discs = new ReelDiscs();
            byReel[reelId] = discs;
        }
        return discs;
    }

    private static void DestroyNode(GameObject node, float delay)
    {
        if (node.TryGetComponent(out DiveReelNode component))
        {
            component.DestroySelf(delay);
        }
        else
        {
            UnityEngine.Object.Destroy(node);
        }
    }

    private static void Send(PathfinderDiscChanged packet)
    {
        NitroxServiceLocator.LocateService<IPacketSender>().Send(packet);
    }
}

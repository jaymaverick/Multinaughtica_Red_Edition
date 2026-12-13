using System.Collections.Generic;
using System.Linq;
using Nitrox.Model.Core;
using Nitrox.Model.DataStructures;
using Nitrox.Model.DataStructures.Unity;
using Nitrox.Model.Subnautica.DataStructures.GameLogic;
using Nitrox.Model.Subnautica.Packets;
using Nitrox.Server.Subnautica.Models.Packets.Core;

namespace Nitrox.Server.Subnautica.Models.GameLogic;

/// <summary>One disc of a Pathfinder Tool as the world file keeps it (<see cref="Serialization.World.WorldData.PathfinderDiscs" />).</summary>
internal sealed class PathfinderDiscData
{
    public NitroxId ReelId { get; set; } = null!;

    public NitroxId DiscId { get; set; } = null!;

    public NitroxVector3 Position { get; set; }

    public NitroxQuaternion Rotation { get; set; } = NitroxQuaternion.Identity;

    public string PlacedBy { get; set; } = string.Empty;
}

/// <summary>
///     The discs of the Pathfinder Tools (docs/coop/PATHFINDER.md): which discs each tool has out, in the order they were thrown, and where they rest. Saved with the world, so the discs stay after a server
///     restart. The registry decides nothing about the world; it keeps the books, so that a client that joins draws the discs that are out and a destroyed tool takes its discs with it.
/// </summary>
/// <remarks>
///     The discs belong to the tool, not to the player who threw them: they stay when that player leaves, and whoever holds the tool can take them back. A tool keeps at most
///     <see cref="PathfinderDiscRules.MAX_DISCS_PER_REEL" /> discs. The same disc again (same tool and id) is accepted and changes nothing, so a repeated packet is harmless.
/// </remarks>
internal sealed class PathfinderDiscRegistry(IPacketSender packetSender)
{
    internal sealed record Disc(NitroxId Id, NitroxVector3 Position, NitroxQuaternion Rotation, string PlacedBy);

    private readonly IPacketSender packetSender = packetSender;
    private readonly Lock gate = new();
    private readonly Dictionary<NitroxId, List<Disc>> byReel = [];

    public int Count(NitroxId reelId)
    {
        lock (gate)
        {
            return byReel.TryGetValue(reelId, out List<Disc>? discs) ? discs.Count : 0;
        }
    }

    public int TotalCount
    {
        get
        {
            lock (gate)
            {
                return byReel.Values.Sum(discs => discs.Count);
            }
        }
    }

    /// <summary>The discs of one tool, in the order they were thrown.</summary>
    public IReadOnlyList<Disc> DiscsOf(NitroxId reelId)
    {
        lock (gate)
        {
            return byReel.TryGetValue(reelId, out List<Disc>? discs) ? discs.ToList() : [];
        }
    }

    /// <summary>
    ///     Records a thrown disc. False (nothing recorded) when the tool already has <see cref="PathfinderDiscRules.MAX_DISCS_PER_REEL" /> discs or the id is used by a disc of another tool. The same disc again is
    ///     accepted (<paramref name="isNew" /> is false then, so the caller does not tell the others twice). <paramref name="first" /> is true for the tool's first disc.
    /// </summary>
    public bool TryPlace(NitroxId reelId, Disc disc, out bool isNew, out bool first)
    {
        isNew = false;
        first = false;
        lock (gate)
        {
            foreach (KeyValuePair<NitroxId, List<Disc>> pair in byReel)
            {
                int index = pair.Value.FindIndex(existing => existing.Id.Equals(disc.Id));
                if (index >= 0)
                {
                    first = index == 0;
                    return pair.Key.Equals(reelId);
                }
            }
            if (!byReel.TryGetValue(reelId, out List<Disc>? discs))
            {
                discs = [];
                byReel[reelId] = discs;
            }
            if (discs.Count >= PathfinderDiscRules.MAX_DISCS_PER_REEL)
            {
                return false;
            }
            first = discs.Count == 0;
            discs.Add(disc);
            isNew = true;
            return true;
        }
    }

    /// <summary>A disc came to rest: its place is updated. False when the tool has no such disc (it was taken back in between).</summary>
    public bool TrySettle(NitroxId reelId, NitroxId discId, NitroxVector3 position, out Disc? settled)
    {
        lock (gate)
        {
            settled = null;
            if (!byReel.TryGetValue(reelId, out List<Disc>? discs))
            {
                return false;
            }
            int index = discs.FindIndex(existing => existing.Id.Equals(discId));
            if (index < 0)
            {
                return false;
            }
            settled = discs[index] with { Position = position };
            discs[index] = settled;
            return true;
        }
    }

    /// <summary>Takes every disc of a tool away; how many there were.</summary>
    public int Clear(NitroxId reelId)
    {
        lock (gate)
        {
            return byReel.Remove(reelId, out List<Disc>? discs) ? discs.Count : 0;
        }
    }

    /// <summary>An entity was destroyed: if it was a Pathfinder Tool with discs out, they are gone and everybody is told.</summary>
    public async Task EntityDestroyedAsync(NitroxId id)
    {
        if (Clear(id) > 0)
        {
            await packetSender.SendPacketToAllAsync(new PathfinderDiscChanged(PathfinderDiscChange.Cleared, id, new NitroxId(), NitroxVector3.Zero, NitroxQuaternion.Identity, NitroxVector3.Zero, false, string.Empty));
        }
    }

    /// <summary>Tells a client that joined about the discs that are out, each tool's in the order they were thrown.</summary>
    public async Task SendSnapshotAsync(SessionId session)
    {
        List<(NitroxId ReelId, List<Disc> Discs)> snapshot;
        lock (gate)
        {
            snapshot = byReel.Select(pair => (pair.Key, pair.Value.ToList())).ToList();
        }
        foreach ((NitroxId reelId, List<Disc> discs) in snapshot)
        {
            for (int i = 0; i < discs.Count; i++)
            {
                Disc disc = discs[i];
                await packetSender.SendPacketAsync(new PathfinderDiscChanged(PathfinderDiscChange.Placed, reelId, disc.Id, disc.Position, disc.Rotation, NitroxVector3.Zero, i == 0, disc.PlacedBy), session);
            }
        }
    }

    /// <summary>The discs for the world file.</summary>
    public List<PathfinderDiscData> ToSaveData()
    {
        lock (gate)
        {
            return byReel.SelectMany(pair => pair.Value.Select(disc => new PathfinderDiscData
                         {
                             ReelId = pair.Key,
                             DiscId = disc.Id,
                             Position = disc.Position,
                             Rotation = disc.Rotation,
                             PlacedBy = disc.PlacedBy
                         }))
                         .ToList();
        }
    }

    /// <summary>
    ///     Takes the discs of a loaded world (in the order they were saved). An entry without ids, at a place that is not in the world, or past the limit of its tool is skipped. <paramref name="isPathfinder" />
    ///     says whether a tool still exists: the discs of a tool that is not in the world any more are dropped. How many were taken.
    /// </summary>
    public int Load(IEnumerable<PathfinderDiscData>? saved, Func<NitroxId, bool> isPathfinder)
    {
        int loaded = 0;
        lock (gate)
        {
            byReel.Clear();
            foreach (PathfinderDiscData data in saved ?? [])
            {
                if (data?.ReelId == null || data.DiscId == null || !PathfinderDiscRules.IsValidPosition(data.Position.X, data.Position.Y, data.Position.Z) || !isPathfinder(data.ReelId))
                {
                    continue;
                }
                if (!byReel.TryGetValue(data.ReelId, out List<Disc>? discs))
                {
                    discs = [];
                    byReel[data.ReelId] = discs;
                }
                if (discs.Count >= PathfinderDiscRules.MAX_DISCS_PER_REEL || discs.Any(existing => existing.Id.Equals(data.DiscId)))
                {
                    continue;
                }
                discs.Add(new Disc(data.DiscId, data.Position, data.Rotation, data.PlacedBy ?? string.Empty));
                loaded++;
            }
        }
        return loaded;
    }
}

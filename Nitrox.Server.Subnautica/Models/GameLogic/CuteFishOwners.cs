using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using Nitrox.Model.Core;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Subnautica.DataStructures.GameLogic;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities;
using Nitrox.Model.Subnautica.Packets;
using Nitrox.Server.Subnautica.Models.Packets.Core;

namespace Nitrox.Server.Subnautica.Models.GameLogic;

/// <summary>The owner of a Cuddlefish as the world file keeps it (<see cref="Serialization.World.WorldData.CuteFishOwners" />).</summary>
internal sealed class CuteFishOwnerData
{
    public NitroxId FishId { get; set; } = null!;

    public string PlayerName { get; set; } = string.Empty;

    /// <summary>The player it was last told to follow, empty when it was told to stay, null when it was told nothing yet.</summary>
    public string? Follower { get; set; }
}

/// <summary>
///     Who released which Cuddlefish. A Cuddlefish only obeys the player who simulates it, so its owner gets the simulation back whenever they have the fish loaded; another player only has it while the owner is
///     offline or far away. Whom a fish was last told to follow is kept too: the fish that a client has loaded forgets it whenever it is unloaded. Saved with the world, by player name like the players
///     themselves.
/// </summary>
internal sealed class CuteFishOwners(SimulationOwnershipData simulationOwnershipData, IPacketSender packetSender, ILogger<CuteFishOwners> logger)
{
    private const string LOG_TAG = "[Cuddlefish]";

    /// <summary>
    ///     The game of the player who simulates a fish sends its position four times a second. When none came for this long (ms) although a player has its place loaded, no game has the fish.
    /// </summary>
    private const long MISSING_AFTER_MS = 10000;

    /// <summary>After this many times without a position the fish is left alone until one comes: respawning it is no help then.</summary>
    private const int MAX_BRING_BACKS = 3;

    private static readonly NitroxTechType cuteFishTechType = new("Cutefish");

    private readonly SimulationOwnershipData simulationOwnershipData = simulationOwnershipData;
    private readonly IPacketSender packetSender = packetSender;
    private readonly ILogger<CuteFishOwners> logger = logger;
    private readonly Lock gate = new();
    private readonly Dictionary<NitroxId, string> ownerByFish = [];
    private readonly Dictionary<NitroxId, string> followerByFish = [];
    private readonly Dictionary<NitroxId, Silence> silenceByFish = [];

    public static bool IsCuteFish(Entity entity) => cuteFishTechType.Equals(entity.TechType);

    public string? OwnerOf(NitroxId fishId)
    {
        lock (gate)
        {
            return ownerByFish.GetValueOrDefault(fishId);
        }
    }

    /// <summary>A player put an entity into the world: a Cuddlefish released into the open water is theirs from now on. One in a containment tank has nobody to follow yet.</summary>
    public void EntityReleased(Entity entity, Player player)
    {
        if (entity is WorldEntity { ParentId: null } && IsCuteFish(entity))
        {
            SetOwner(entity.Id, player.Name);
            lock (gate)
            {
                followerByFish.Remove(entity.Id);
            }
            logger.ZLogInformation($"{LOG_TAG} {player.Name} released {entity.Id} and is its owner");
        }
    }

    public string? FollowerOf(NitroxId fishId)
    {
        lock (gate)
        {
            return followerByFish.GetValueOrDefault(fishId);
        }
    }

    /// <summary>
    ///     The player who controls a fish told it to follow them or to stay. A fish that follows stays under the control of that player wherever they go: its position is known by the cell it was in, which they
    ///     may have left before the fish catches up, and the server would then take the fish from them and leave it there.
    /// </summary>
    /// <returns>False when the sender does not control the fish.</returns>
    public bool TrySetFollow(Entity entity, Player player, bool follow, out string follower)
    {
        follower = follow ? player.Name : string.Empty;
        if (!IsCuteFish(entity) || simulationOwnershipData.GetPlayerForLock(entity.Id) != player)
        {
            logger.ZLogInformation($"{LOG_TAG} {player.Name} told {entity.Id} to {(follow ? "follow" : "stay")} but does not control it, ignored");
            return false;
        }

        if (follow)
        {
            player.OutOfCellVisibleEntities.Add(entity.Id);
        }
        else
        {
            player.OutOfCellVisibleEntities.Remove(entity.Id);
        }
        lock (gate)
        {
            followerByFish[entity.Id] = follower;
        }
        logger.ZLogInformation($"{LOG_TAG} {entity.Id} {(follow ? $"follows {player.Name}" : $"stays, told by {player.Name}")}");
        return true;
    }

    /// <summary>Tells a client that joined whom the fish follow.</summary>
    public async Task SendSnapshotAsync(SessionId session)
    {
        List<KeyValuePair<NitroxId, string>> snapshot;
        lock (gate)
        {
            snapshot = followerByFish.ToList();
        }
        foreach ((NitroxId fishId, string follower) in snapshot)
        {
            await packetSender.SendPacketAsync(new CuteFishFollowChanged(fishId, follower), session);
        }
    }

    /// <summary>Makes a player the owner of every fish that has one. A fish that another player controls goes to them with its next position, if they have it loaded.</summary>
    /// <returns>The number of fish.</returns>
    public int GiveAllTo(string playerName)
    {
        lock (gate)
        {
            foreach (NitroxId fishId in ownerByFish.Keys.ToList())
            {
                logger.ZLogInformation($"{LOG_TAG} {fishId} was owned by {ownerByFish[fishId]}, {playerName} is its owner now");
                ownerByFish[fishId] = playerName;
            }
            return ownerByFish.Count;
        }
    }

    public List<NitroxId> OwnedFish()
    {
        lock (gate)
        {
            return ownerByFish.Keys.ToList();
        }
    }

    /// <summary>The game of the player who simulates the entity has it.</summary>
    public void PositionReceived(WorldEntity entity, long now)
    {
        if (!IsCuteFish(entity))
        {
            return;
        }
        lock (gate)
        {
            silenceByFish.Remove(entity.Id);
        }
    }

    /// <summary>
    ///     Finds out whether a fish is missing: at least one player has its place loaded, but its position did not come for <see cref="MISSING_AFTER_MS" />. A client can unload its copy without anybody noticing,
    ///     and the server would only send the fish again once the place is loaded anew. The simulation goes to a player who is there, to the owner if possible.
    /// </summary>
    /// <param name="viewers">The players who have to get the fish again.</param>
    /// <param name="simulation">Who simulates it now, to broadcast.</param>
    public bool TryFindMissing(WorldEntity fish, IEnumerable<Player> connectedPlayers, long now, out List<Player> viewers, [NotNullWhen(true)] out SimulatedEntity? simulation)
    {
        viewers = [];
        simulation = null;
        if (fish is not GlobalRootEntity && fish.ParentId == null)
        {
            viewers = connectedPlayers.Where(player => player.HasCellLoaded(fish.AbsoluteEntityCell)).ToList();
        }
        string? ownerName;
        lock (gate)
        {
            if (viewers.Count == 0)
            {
                silenceByFish.Remove(fish.Id);
                return false;
            }
            if (!silenceByFish.TryGetValue(fish.Id, out Silence silence))
            {
                silenceByFish[fish.Id] = new Silence(now, 0);
                return false;
            }
            if (silence.BringBacks >= MAX_BRING_BACKS || now - silence.Since < MISSING_AFTER_MS)
            {
                return false;
            }
            silenceByFish[fish.Id] = new Silence(now, silence.BringBacks + 1);
            ownerName = ownerByFish.GetValueOrDefault(fish.Id);
        }

        Player? holder = simulationOwnershipData.GetPlayerForLock(fish.Id);
        if (holder == null || !viewers.Contains(holder))
        {
            if (holder != null)
            {
                simulationOwnershipData.RevokeIfOwner(fish.Id, holder);
                holder.OutOfCellVisibleEntities.Remove(fish.Id);
            }
            holder = viewers.FirstOrDefault(player => player.Name == ownerName) ?? viewers[0];
            if (!simulationOwnershipData.TryToAcquire(fish.Id, holder, SimulationLockType.TRANSIENT))
            {
                return false;
            }
        }
        logger.ZLogWarning($"{LOG_TAG} {fish.Id} was missing in every game although {string.Join(" and ", viewers.Select(player => player.Name))} should see it: brought back at {fish.Transform.Position} (cell level {fish.Level}), controlled by {holder.Name}");
        simulation = new SimulatedEntity(fish.Id, holder.SessionId, true, SimulationLockType.TRANSIENT);
        return true;
    }

    /// <summary>
    ///     Called with the positions that the simulating player sends. Hands the simulation of a Cuddlefish back to its owner when they are online and have it loaded. A fish without an owner (released before
    ///     owners were kept) gets the player who simulates it.
    /// </summary>
    /// <returns>True with the change to broadcast when the simulation moved.</returns>
    public bool TryReturnToOwner(WorldEntity entity, Player simulatingPlayer, IEnumerable<Player> connectedPlayers, [NotNullWhen(true)] out SimulatedEntity? change)
    {
        change = null;
        if (!IsCuteFish(entity) || entity.ParentId != null)
        {
            return false;
        }

        string? ownerName = OwnerOf(entity.Id);
        if (ownerName == null)
        {
            SetOwner(entity.Id, simulatingPlayer.Name);
            logger.ZLogInformation($"{LOG_TAG} {entity.Id} had no owner, {simulatingPlayer.Name} controls it and is its owner now");
            return false;
        }
        if (ownerName == simulatingPlayer.Name)
        {
            return false;
        }

        Player? owner = connectedPlayers.FirstOrDefault(player => player.Name == ownerName);
        // A player counts as connected during their loading screen, but has no cell loaded then: the fish would stand still until they are in the game
        if (owner == null || !owner.CanSee(entity) || owner.GetVisibleCells().Count == 0)
        {
            return false;
        }
        if (!simulationOwnershipData.TryGetLock(entity.Id, out SimulationOwnershipData.PlayerLock currentLock) || currentLock.LockType != SimulationLockType.TRANSIENT ||
            !simulationOwnershipData.RevokeIfOwner(entity.Id, simulatingPlayer))
        {
            return false;
        }
        if (!simulationOwnershipData.TryToAcquire(entity.Id, owner, SimulationLockType.TRANSIENT))
        {
            // Someone else took it in between, they send its position next
            return false;
        }

        simulatingPlayer.OutOfCellVisibleEntities.Remove(entity.Id);
        logger.ZLogInformation($"{LOG_TAG} {entity.Id} goes back from {simulatingPlayer.Name} to its owner {owner.Name}");
        change = new SimulatedEntity(entity.Id, owner.SessionId, true, SimulationLockType.TRANSIENT);
        return true;
    }

    public List<CuteFishOwnerData> ToSaveData()
    {
        lock (gate)
        {
            return ownerByFish.Select(pair => new CuteFishOwnerData { FishId = pair.Key, PlayerName = pair.Value, Follower = followerByFish.GetValueOrDefault(pair.Key) }).ToList();
        }
    }

    /// <summary>Takes the owners of a loaded world. Those of a fish that is not in the world any more are dropped.</summary>
    public void Load(IEnumerable<CuteFishOwnerData>? saved, Func<NitroxId, Entity?> find)
    {
        lock (gate)
        {
            ownerByFish.Clear();
            followerByFish.Clear();
            silenceByFish.Clear();
            foreach (CuteFishOwnerData data in saved ?? [])
            {
                if (data?.FishId == null || string.IsNullOrEmpty(data.PlayerName))
                {
                    continue;
                }
                if (find(data.FishId) is not { } fish)
                {
                    logger.ZLogWarning($"{LOG_TAG} {data.FishId} of {data.PlayerName} is not in the world any more");
                    continue;
                }
                ownerByFish[data.FishId] = data.PlayerName;
                if (data.Follower != null)
                {
                    followerByFish[data.FishId] = data.Follower;
                }
                string place = fish is WorldEntity worldEntity ? $"at {worldEntity.Transform.Position} (cell level {worldEntity.Level})" : "in an inventory";
                logger.ZLogInformation($"{LOG_TAG} {data.FishId} of {data.PlayerName} is {place}, {(string.IsNullOrEmpty(data.Follower) ? "follows nobody" : $"follows {data.Follower}")}");
            }
        }
    }

    /// <param name="Since">Since when (<see cref="Environment.TickCount64" />) a player should see the fish but no position came.</param>
    /// <param name="BringBacks">How often it was sent again since then.</param>
    private readonly record struct Silence(long Since, int BringBacks);

    private void SetOwner(NitroxId fishId, string playerName)
    {
        lock (gate)
        {
            ownerByFish[fishId] = playerName;
        }
    }
}

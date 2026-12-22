using System.Collections.Generic;
using Nitrox.Model.DataStructures;

namespace NitroxClient.GameLogic;

/// <summary>
/// Whom each Cuddlefish was last told to follow, as the server knows it: a player's name, or empty for a fish that stays. Kept apart from the fish, which is made anew whenever it is loaded.
/// </summary>
public class CuteFishFollowers
{
    private readonly Dictionary<NitroxId, string> followerByFish = [];

    public void Set(NitroxId fishId, string follower) => followerByFish[fishId] = follower ?? string.Empty;

    public bool TryGet(NitroxId fishId, out string follower) => followerByFish.TryGetValue(fishId, out follower);

    public void Forget(NitroxId fishId) => followerByFish.Remove(fishId);
}

using System.Collections;
using Nitrox.Model.DataStructures;
using NitroxClient.GameLogic.Spawning.Abstract;
using NitroxClient.MonoBehaviours;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Bases;
using UnityEngine;

namespace NitroxClient.GameLogic.Spawning.Bases;

public class BaseLeakEntitySpawner : SyncEntitySpawner<BaseLeakEntity>
{
    private readonly LiveMixinManager liveMixinManager;

    public BaseLeakEntitySpawner(LiveMixinManager liveMixinManager)
    {
        this.liveMixinManager = liveMixinManager;
    }

    protected override IEnumerator SpawnAsync(BaseLeakEntity entity, TaskResult<Optional<GameObject>> result)
    {
        SpawnSync(entity, result);
        yield break;
    }

    protected override bool SpawnsOwnChildren(BaseLeakEntity entity) => false;

    protected override bool SpawnSync(BaseLeakEntity entity, TaskResult<Optional<GameObject>> result)
    {
        if (!NitroxEntity.TryGetComponentFrom(entity.ParentId, out BaseHullStrength baseHullStrength))
        {
            Log.Error($"[{nameof(BaseLeakEntitySpawner)}] Couldn't find a {nameof(BaseHullStrength)} from id {entity.ParentId}");
            return true;
        }

        BaseLeakManager baseLeakManager = baseHullStrength.gameObject.EnsureComponent<BaseLeakManager>();
        // A crack this client did not know yet (a new crack of the player who simulates the hull, or one stored on the server put back): where it lands can be compared with where
        // it was made. The updates of a crack this client knows already (each step of a weld) are not logged, and a resync logs the cracks it puts back itself
        if (!baseLeakManager.TryGetAbsoluteCellId(baseLeakManager.Absolute(entity.RelativeCell.ToUnity()), out NitroxId knownId) || knownId != entity.Id)
        {
            Log.Info($"[BaseCracks] crack {entity.Id} from the server put on base {entity.ParentId} at {baseLeakManager.DescribeCell(entity.RelativeCell.ToUnity())}, health {entity.Health:F0}");
        }
        baseLeakManager.EnsureLeak(entity.RelativeCell.ToUnity(), entity.Id, entity.Health);
        return true;
    }
}

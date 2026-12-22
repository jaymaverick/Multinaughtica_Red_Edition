using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;
using NitroxClient.GameLogic.Bases;
using NitroxClient.GameLogic.Spawning.Metadata.Processor.Abstract;
using UnityEngine;

namespace NitroxClient.GameLogic.Spawning.Metadata.Processor;

public class BulkheadDoorMetadataProcessor : EntityMetadataProcessor<BulkheadDoorMetadata>
{
    public override void ProcessMetadata(GameObject gameObject, BulkheadDoorMetadata metadata)
    {
        if (gameObject.TryGetComponent(out Base @base))
        {
            // Without a face it is from an older save, which did not say which door of the base it meant
            if (metadata.Face.HasValue && !BulkheadDoorSync.TryApply(@base, metadata.Face.Value, metadata.Opened))
            {
                Log.Warn($"[{nameof(BulkheadDoorMetadataProcessor)}] {gameObject.name} has no bulkhead door at {metadata.Face}");
            }
            return;
        }

        BulkheadDoor bulkheadDoor = gameObject.GetComponentInChildren<BulkheadDoor>(true);
        if (!bulkheadDoor)
        {
            Log.Warn($"[{nameof(BulkheadDoorMetadataProcessor)}] No BulkheadDoor component found on {gameObject.name} or its children");
            return;
        }

        BulkheadDoorSync.Apply(bulkheadDoor, metadata.Opened);
    }
}

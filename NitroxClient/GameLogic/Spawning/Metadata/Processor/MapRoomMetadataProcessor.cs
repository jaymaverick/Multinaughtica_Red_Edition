using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;
using Nitrox.Model.Subnautica.Packets;
using NitroxClient.Communication;
using NitroxClient.GameLogic.Spawning.Metadata.Processor.Abstract;
using UnityEngine;

namespace NitroxClient.GameLogic.Spawning.Metadata.Processor;

public class MapRoomMetadataProcessor : EntityMetadataProcessor<MapRoomMetadata>
{
    public override void ProcessMetadata(GameObject gameObject, MapRoomMetadata metadata)
    {
        if (!gameObject.TryGetComponent(out MapRoomFunctionality mapRoom))
        {
            Log.Error($"[{nameof(MapRoomMetadataProcessor)}] Could not find MapRoomFunctionality on {gameObject.name}");
            return;
        }

        // Where the cameras of its docks are (only those listed: a report of another player's scan target lists none)
        ScannerRoomCameraSync.ApplyRoom(mapRoom, metadata);

        // A room whose scan target is not known (a save written while the target was lost on load) keeps what it scans for
        if (metadata.TypeToScan == null)
        {
            return;
        }
        TechType typeToScan = metadata.TypeToScan.ToUnity();
        // StartScanning starts the scan over (nodes found, time of the last scan): only when the type really is another one
        if (mapRoom.typeToScan == typeToScan)
        {
            return;
        }

        TechType before = mapRoom.typeToScan;
        // The patch on StartScanning would send what was just received back
        using (PacketSuppressor<EntityMetadataUpdate>.Suppress())
        {
            mapRoom.StartScanning(typeToScan);
        }
        ScannerRoomLog.TargetReceived(mapRoom, before, mapRoom.typeToScan);
    }
}

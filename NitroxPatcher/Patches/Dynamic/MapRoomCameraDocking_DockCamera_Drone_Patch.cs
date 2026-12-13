using System.Reflection;
using NitroxClient.GameLogic;
using NitroxClient.MonoBehaviours.Cyclops;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>A Scout Drone docks nowhere (the game's dock of a scanner room takes any camera that enters its trigger): it flies until its time is up.</summary>
public sealed partial class MapRoomCameraDocking_DockCamera_Drone_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((MapRoomCameraDocking t) => t.DockCamera(default));

    public static bool Prefix(MapRoomCamera camera)
    {
        return !ScoutDrone.Of(camera, out _);
    }

    public static void Postfix(MapRoomCameraDocking __instance, MapRoomCamera camera)
    {
        if (ScoutDrone.Of(camera, out _))
        {
            return;
        }
        ScannerRoomLog.Docked(__instance, camera, true);
        ScannerRoomCameras.KeepLocal(camera);
    }
}

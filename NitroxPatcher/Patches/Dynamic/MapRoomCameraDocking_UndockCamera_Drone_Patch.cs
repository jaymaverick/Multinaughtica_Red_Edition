using System.Reflection;
using NitroxClient.GameLogic;
using NitroxClient.MonoBehaviours.Cyclops;
using UnityEngine;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
/// A scout drone that leaves the dock of a Cyclops is let go of the hull and given the hull's speed (the game puts it at the undock pose and makes it a free body with no speed at all, which a moving Cyclops
/// would leave behind in a jolt).
/// </summary>
public sealed partial class MapRoomCameraDocking_UndockCamera_Drone_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((MapRoomCameraDocking t) => t.UndockCamera());

    public static bool Prefix(MapRoomCameraDocking __instance, out MapRoomCamera __state)
    {
        __state = __instance.camera;
        // The operator flew it home with a move key held: the game's first move input after the dock would undock it in the same frame (the play-test of 2026-12-13 saw Dock and Undock in one millisecond,
        // which left the drone "out" at the dock against the hull); it stays until the keys are let go
        if (__state && __instance.GetComponent<DroneDockMarker>() && ScoutDrone.Of(__state, out ScoutDrone held) && held.HoldInDock && held.LocalOperator)
        {
            __state = null;
            return false;
        }
        return true;
    }

    public static void Postfix(MapRoomCameraDocking __instance, MapRoomCamera __state)
    {
        DroneDockMarker marker = __instance.GetComponent<DroneDockMarker>();
        if (__state && !marker)
        {
            ScannerRoomLog.Docked(__instance, __state, false);
            ScannerRoomCameras.KeepLocal(__state);
        }
        if (!__state || !marker || !ScoutDrone.Of(__state, out ScoutDrone drone))
        {
            return;
        }
        __state.transform.SetParent(null, true);
        // on the client that flies it, a free body that physics moves and that cannot pass through a wall at twice a Seamoth's speed (the copies on the other clients are placed by the movement replicator)
        if (drone.LocalOperator)
        {
            drone.ConfigureFlightBody();
        }
        Rigidbody hull = __instance.GetComponentInParent<Rigidbody>();
        if (hull && __state.rigidBody && !__state.rigidBody.isKinematic)
        {
            __state.rigidBody.velocity = hull.velocity;
        }
        // Flown out by its operator, picked up, or let go because the module went out: told to the server (not when the bay carries out what the server said)
        if (marker.Bay)
        {
            marker.Bay.ReportDock(drone, false);
        }
    }
}

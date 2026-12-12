using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection;
using NitroxClient.Communication;
using NitroxClient.GameLogic;
using NitroxClient.GameLogic.FMOD;
using NitroxClient.GameLogic.Spawning.Metadata.Extractor;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;
using Nitrox.Model.Subnautica.Packets;
using UWE;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
///     Sends the lights of a Seamoth when the client that holds it (its pilot) switches them. A copy on another client that changes its lights on its own (not from the server) does not send them:
///     that would put its own view on the server and on everybody. It is put back to the server's state instead (<see cref="VehicleLightsState" />).
/// </summary>
public sealed partial class SeaMoth_onLightsToggled_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((SeaMoth t) => t.onLightsToggled(default(bool)));

    public static void Postfix(SeaMoth __instance)
    {
        if (!__instance.toggleLights || !__instance.TryGetIdOrWarn(out NitroxId id))
        {
            return;
        }

        bool lightsOn = __instance.toggleLights.GetLightsActive();
        bool fromServer = PacketSuppressor<EntityMetadataUpdate>.IsSuppressed;
        bool holds = Resolve<SimulationOwnership>().HasAnyLockType(id) || (Player.main && Player.main.GetVehicle() == __instance);

        switch (VehicleLightsState.Decide(id, lightsOn, fromServer, holds))
        {
            case VehicleLightsState.LightsChange.Send:
                VehicleLightsState.Remember(id, lightsOn);
                Log.Info($"[VehicleLights] Seamoth {id} lights {OnOff(lightsOn)} on this client, which holds it: sent to the server and the others");
                SeamothMetadata metadata = Resolve<SeamothMetadataExtractor>().Extract(__instance);
                Resolve<Entities>().BroadcastMetadataUpdate(id, metadata);
                break;
            case VehicleLightsState.LightsChange.PutBack:
                VehicleLightsState.TryGet(id, out bool serverOn);
                Log.Warn($"[VehicleLights] Seamoth {id} lights turned {OnOff(lightsOn)} on this client, which does not hold it: not sent, put back to the server's {OnOff(serverOn)}. Caused by: {Caller()}");
                CoroutineHost.StartCoroutine(PutBack(__instance, id));
                break;
            case VehicleLightsState.LightsChange.Ignore:
                Log.Info($"[VehicleLights] Seamoth {id} lights {OnOff(lightsOn)} on this client, which does not hold it: not sent. Caused by: {Caller()}");
                break;
        }
    }

    /// <summary>A frame later, so that the switch that is running ends first; the copy gets the server's state if it still differs and this client still does not hold it.</summary>
    private static IEnumerator PutBack(SeaMoth seamoth, NitroxId id)
    {
        yield return null;
        if (!seamoth || !seamoth.toggleLights || !VehicleLightsState.TryGet(id, out bool serverOn) || seamoth.toggleLights.GetLightsActive() == serverOn || Resolve<SimulationOwnership>().HasAnyLockType(id))
        {
            yield break;
        }
        using (PacketSuppressor<EntityMetadataUpdate>.Suppress())
        using (FMODSystem.SuppressSendingSounds())
        {
            seamoth.toggleLights.SetLightsActive(serverOn);
        }
    }

    private static string OnOff(bool on) => on ? "on" : "off";

    /// <summary>The methods that led to the switch, to find what turns the lights of a copy (logged only for a change that should not happen).</summary>
    private static string Caller()
    {
        StackFrame[] frames = new StackTrace(2, false).GetFrames();
        if (frames == null)
        {
            return "unknown";
        }
        List<string> names = [];
        foreach (StackFrame frame in frames)
        {
            MethodBase method = frame.GetMethod();
            if (method == null)
            {
                continue;
            }
            names.Add($"{(method.DeclaringType != null ? method.DeclaringType.Name : "?")}.{method.Name}");
            if (names.Count == 6)
            {
                break;
            }
        }
        return string.Join(" < ", names);
    }
}

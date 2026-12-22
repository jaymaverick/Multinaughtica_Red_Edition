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
        // The game switches the lights on by itself when the Seamoth gets power (its battery is put in at every spawn): that is not the pilot's switch
        bool byPowerOn = lightsOn && !fromServer && CameFromPowerChange();

        switch (VehicleLightsState.Decide(id, lightsOn, fromServer, holds, byPowerOn))
        {
            case VehicleLightsState.LightsChange.Send:
                VehicleLightsState.Remember(id, lightsOn);
                Log.Info($"[VehicleLights] Seamoth {id} lights {OnOff(lightsOn)} on this client, which holds it: sent to the server and the others");
                SeamothMetadata metadata = Resolve<SeamothMetadataExtractor>().Extract(__instance);
                Resolve<Entities>().BroadcastMetadataUpdate(id, metadata);
                break;
            case VehicleLightsState.LightsChange.PutBack:
                VehicleLightsState.TryGet(id, out bool serverOn);
                if (byPowerOn)
                {
                    Log.Info($"[VehicleLights] Seamoth {id} lights turned on by the game when it got power: not sent, put back to the server's {OnOff(serverOn)}");
                }
                else
                {
                    Log.Warn($"[VehicleLights] Seamoth {id} lights turned {OnOff(lightsOn)} on this client, which does not hold it: not sent, put back to the server's {OnOff(serverOn)}. Caused by: {Caller()}");
                }
                CoroutineHost.StartCoroutine(PutBack(__instance, id, byPowerOn));
                break;
            case VehicleLightsState.LightsChange.Ignore:
                Log.Info($"[VehicleLights] Seamoth {id} lights {OnOff(lightsOn)} on this client{(byPowerOn ? ", by the game when it got power" : ", which does not hold it")}: not sent. Caused by: {Caller()}");
                break;
        }
    }

    /// <summary>A frame later, so that the switch that is running ends first; the copy gets the server's state if it still differs and this client still does not hold it.</summary>
    private static IEnumerator PutBack(SeaMoth seamoth, NitroxId id, bool byPowerOn)
    {
        yield return null;
        // A holder keeps a switch of its own made in the meantime; a switch by the power is put back on the holder too
        if (!seamoth || !seamoth.toggleLights || !VehicleLightsState.TryGet(id, out bool serverOn) || seamoth.toggleLights.GetLightsActive() == serverOn ||
            (!byPowerOn && Resolve<SimulationOwnership>().HasAnyLockType(id)))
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

    /// <summary>
    ///     Whether the game called this switch because the Seamoth's power changed (ToggleLights.OnPoweredChanged, from EnergyMixin.NotifyPowered when a battery is put in). Read from the calls
    ///     instead of a patch on that method, whose parameters this build cannot check; runs only when the lights change.
    /// </summary>
    private static bool CameFromPowerChange()
    {
        StackFrame[] frames = new StackTrace(1, false).GetFrames();
        if (frames == null)
        {
            return false;
        }
        foreach (StackFrame frame in frames)
        {
            MethodBase method = frame.GetMethod();
            if (method != null && method.Name.Contains("OnPoweredChanged"))
            {
                return true;
            }
        }
        return false;
    }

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

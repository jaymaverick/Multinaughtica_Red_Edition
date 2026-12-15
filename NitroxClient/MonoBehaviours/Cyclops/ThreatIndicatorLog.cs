using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Text;
using Nitrox.Model.Core;
using Nitrox.Model.DataStructures;
using NitroxClient.GameLogic;
using NitroxClient.GameLogic.Navigator;
using NitroxClient.GameLogic.PlayerLogic;
using UnityEngine;

namespace NitroxClient.MonoBehaviours.Cyclops;

/// <summary>
/// Logs what the threat indicator of a Cyclops (the game's <c>CyclopsSonarDisplay</c>, the hologram to the right of the helm) shows on this client, and what it should show, with the tag
/// <c>[ThreatIndicator]</c>. Changes nothing in the game. Only the Cyclops the local player is aboard is watched, and only changes are logged:
/// <list type="bullet">
///     <item>a dot or triangle appears on or leaves the indicator (<see cref="OnShown" />, and a removed ping is noticed by the next check);</item>
///     <item>a leviathan or other danger comes within the indicator's range, or leaves it, with whether the indicator shows it, who simulates it and what its Cyclops attack aims at;</item>
///     <item>a dangerous creature rams a Cyclops (on the client that simulates the creature), and the target of a creature's Cyclops attack changes (on every client);</item>
///     <item>once per boarding, the parts of the indicator (to find its small Cyclops model) and the size of the hull, and where each player's dot is drawn against where the player stands
///     (only when the player has moved more than <see cref="PLAYER_MOVE_LOG_METRES" />), for the misplaced player dots.</item>
/// </list>
/// </summary>
public static class ThreatIndicatorLog
{
    public const string TAG = "[ThreatIndicator]";

    /// <summary>How often (seconds) the creatures around the Cyclops are compared with the indicator. The game's own check runs every 0.5 s.</summary>
    private const float CHECK_INTERVAL = 1f;

    /// <summary>Creatures this much beyond the indicator's own range are still listed, to see one that should come in.</summary>
    private const float RANGE_MARGIN = 1.25f;

    private const float FALLBACK_RANGE = 150f;
    private const float PLAYER_MOVE_LOG_METRES = 2f;
    private const float PLAYER_LOG_MIN_INTERVAL = 2f;
    private const float RAM_LOG_INTERVAL = 5f;
    private const int MAX_PARTS_LOGGED = 40;

    private sealed class Shown
    {
        public CyclopsHUDSonarPing Ping;
        public GameObject Entity;
        public string What;
        public string CyclopsName;
    }

    private sealed class CreatureState
    {
        public bool InRange;
        public bool OnIndicator;
        public string TargetName;
        public bool SimulatedHere;
        public string What;
    }

    private sealed class PlayerDot
    {
        public Vector3 LastLoggedHull;
        public float LastLoggedTime = float.NegativeInfinity;
    }

    private sealed class LastTarget
    {
        public string Name;
    }

    private sealed class LastRam
    {
        public float Time = float.NegativeInfinity;
    }

    // Key: the instance id of the shown object (creature, decoy or player body)
    private static readonly Dictionary<int, Shown> shown = [];
    private static readonly Dictionary<int, CreatureState> creatureStates = [];
    private static readonly Dictionary<int, PlayerDot> playerDots = [];
    private static readonly HashSet<int> dumpedDisplays = [];
    private static readonly List<Creature> nearby = [];
    private static readonly List<int> scratch = [];
    private static readonly ConditionalWeakTable<AttackCyclops, LastTarget> lastTargets = new();
    private static readonly ConditionalWeakTable<AttackCyclops, LastRam> lastRams = new();

    private static SubRoot watchedCyclops;
    private static bool failed;
    private static float nextCheck;

    /// <summary>The game put a new ping on the indicator (called after <c>CyclopsSonarDisplay.NewEntityOnSonar</c>).</summary>
    public static void OnShown(CyclopsHUDSonarPing ping, CyclopsSonarCreatureDetector.EntityData entityData)
    {
        if (failed)
        {
            return;
        }
        try
        {
            OnShownCore(ping, entityData);
        }
        catch (Exception exception)
        {
            Fail(exception);
        }
    }

    private static void OnShownCore(CyclopsHUDSonarPing ping, CyclopsSonarCreatureDetector.EntityData entityData)
    {
        if (!ping || !entityData.gameObject)
        {
            return;
        }
        GameObject entity = entityData.gameObject;
        SubRoot cyclops = ping.GetComponentInParent<SubRoot>();
        string cyclopsName = cyclops ? cyclops.name : "unknown Cyclops";
        string what = Describe(entity);
        shown[entity.GetInstanceID()] = new Shown { Ping = ping, Entity = entity, What = what, CyclopsName = cyclopsName };

        string distance = cyclops ? $"{Vector3.Distance(cyclops.transform.position, entity.transform.position):F0} m" : "?";
        Log.Info($"{TAG} {cyclopsName} now shows {what} (entity type {entityData.entityType}={(int)entityData.entityType}) at {distance}{CreatureDetails(entity, cyclops)}");
    }

    /// <summary>Called after every run of the game's <c>CyclopsSonarCreatureDetector.CheckForCreaturesInRange</c> (every 0.5 s on every Cyclops whose detector runs).</summary>
    public static void OnDetectorCheck(CyclopsSonarCreatureDetector detector)
    {
        if (failed)
        {
            return;
        }
        try
        {
            OnDetectorCheckCore(detector);
        }
        catch (Exception exception)
        {
            Fail(exception);
        }
    }

    private static void OnDetectorCheckCore(CyclopsSonarCreatureDetector detector)
    {
        if (!detector || !Player.main)
        {
            return;
        }
        SubRoot cyclops = detector.GetComponentInParent<SubRoot>();
        if (!cyclops)
        {
            return;
        }
        if (Player.main.currentSub != cyclops)
        {
            if (watchedCyclops == cyclops)
            {
                Log.Info($"{TAG} stopped watching the indicator of {cyclops.name} (the local player left it)");
                watchedCyclops = null;
            }
            return;
        }
        if (watchedCyclops != cyclops)
        {
            OnBoarded(cyclops);
        }
        if (Time.unscaledTime < nextCheck)
        {
            return;
        }
        nextCheck = Time.unscaledTime + CHECK_INTERVAL;

        CyclopsSonarDisplay display = cyclops.GetComponentInChildren<CyclopsSonarDisplay>(true);
        CheckRemovedPings();
        CheckCreatures(cyclops, ReadRange(display));
        CheckPlayerDots(cyclops, display);
    }

    /// <summary>On the client that simulates the creature: its Cyclops attack aims at something new. Logged only on a change.</summary>
    public static void OnLocalTarget(AttackCyclops attackCyclops)
    {
        if (failed)
        {
            return;
        }
        try
        {
            OnLocalTargetCore(attackCyclops);
        }
        catch (Exception exception)
        {
            Fail(exception);
        }
    }

    private static void OnLocalTargetCore(AttackCyclops attackCyclops)
    {
        if (!attackCyclops)
        {
            return;
        }
        LogTargetChange(attackCyclops, "simulated here");
    }

    /// <summary>On a client that does not simulate the creature: the simulating player sent the target of its Cyclops attack. Logged only on a change.</summary>
    public static void OnRemoteTarget(AttackCyclops attackCyclops)
    {
        if (failed)
        {
            return;
        }
        try
        {
            OnRemoteTargetCore(attackCyclops);
        }
        catch (Exception exception)
        {
            Fail(exception);
        }
    }

    private static void OnRemoteTargetCore(AttackCyclops attackCyclops)
    {
        if (!attackCyclops)
        {
            return;
        }
        LogTargetChange(attackCyclops, "from the simulating player");
    }

    /// <summary>On the client that simulates the creature: it ran into a Cyclops with players aboard, which makes it attack.</summary>
    public static void OnRam(AttackCyclops attackCyclops, GameObject cyclopsObject)
    {
        if (failed)
        {
            return;
        }
        try
        {
            OnRamCore(attackCyclops, cyclopsObject);
        }
        catch (Exception exception)
        {
            Fail(exception);
        }
    }

    private static void OnRamCore(AttackCyclops attackCyclops, GameObject cyclopsObject)
    {
        if (!attackCyclops || !cyclopsObject)
        {
            return;
        }
        LastRam last = lastRams.GetValue(attackCyclops, _ => new LastRam());
        if (Time.unscaledTime - last.Time < RAM_LOG_INTERVAL)
        {
            return;
        }
        last.Time = Time.unscaledTime;
        bool onIndicator = shown.TryGetValue(attackCyclops.gameObject.GetInstanceID(), out Shown entry) && entry.Ping;
        Log.Info($"{TAG} {Describe(attackCyclops.gameObject)} rammed {cyclopsObject.name}; on this client's indicator: {(onIndicator ? "yes" : "no")}{CreatureDetails(attackCyclops.gameObject, null)}");
    }

    /// <summary>A log line must never break the game: after the first error the log stops for the session.</summary>
    private static void Fail(Exception exception)
    {
        failed = true;
        Log.Error(exception, $"{TAG} the threat indicator log failed and is switched off for this session");
    }

    private static void LogTargetChange(AttackCyclops attackCyclops, string source)
    {
        GameObject target = attackCyclops.currentTarget;
        string targetName = target ? target.name : "nothing";
        LastTarget last = lastTargets.GetValue(attackCyclops, _ => new LastTarget());
        if (last.Name == targetName)
        {
            return;
        }
        last.Name = targetName;
        string distance = target ? $" at {Vector3.Distance(target.transform.position, attackCyclops.transform.position):F0} m" : "";
        Log.Info($"{TAG} {Describe(attackCyclops.gameObject)} now attacks {targetName}{distance} ({source}, aggressiveToNoise={attackCyclops.aggressiveToNoise.Value:F2})");
    }

    private static void OnBoarded(SubRoot cyclops)
    {
        watchedCyclops = cyclops;
        creatureStates.Clear();
        playerDots.Clear();
        CyclopsSonarDisplay display = cyclops.GetComponentInChildren<CyclopsSonarDisplay>(true);
        Log.Info(string.Concat($"{TAG} watching the indicator of {cyclops.name}: display {(display ? (display.isActiveAndEnabled ? "on" : "switched off") : "missing")}, range {ReadRange(display):F0} m, ",
                               $"{ReadUnitsPerMetre(display):F5} display units per metre"));
        if (display && dumpedDisplays.Add(display.GetInstanceID()))
        {
            DumpParts(cyclops, display);
        }
    }

    private static void CheckRemovedPings()
    {
        scratch.Clear();
        foreach (KeyValuePair<int, Shown> pair in shown)
        {
            if (!pair.Value.Ping)
            {
                scratch.Add(pair.Key);
            }
        }
        foreach (int key in scratch)
        {
            Shown entry = shown[key];
            shown.Remove(key);
            string distance = entry.Entity && watchedCyclops ? $" at {Vector3.Distance(watchedCyclops.transform.position, entry.Entity.transform.position):F0} m" : " (gone from the world)";
            Log.Info($"{TAG} {entry.CyclopsName} no longer shows {entry.What}{distance}");
        }
    }

    private static void CheckCreatures(SubRoot cyclops, float range)
    {
        float listRange = range * RANGE_MARGIN;
        NavigatorContacts.CollectDangers(cyclops.transform.position, listRange, nearby);

        HashSet<int> seen = [];
        foreach (Creature creature in nearby)
        {
            int key = creature.gameObject.GetInstanceID();
            seen.Add(key);
            bool inRange = Vector3.Distance(cyclops.transform.position, creature.transform.position) <= range;
            bool onIndicator = shown.TryGetValue(key, out Shown entry) && entry.Ping;
            AttackCyclops attack = creature.GetComponent<AttackCyclops>();
            GameObject target = attack ? attack.currentTarget : null;
            string targetName = target ? target.name : "nothing";
            bool simulatedHere = IsSimulatedHere(creature.gameObject);

            if (creatureStates.TryGetValue(key, out CreatureState state) &&
                state.InRange == inRange && state.OnIndicator == onIndicator && state.TargetName == targetName && state.SimulatedHere == simulatedHere)
            {
                continue;
            }
            creatureStates[key] = new CreatureState { InRange = inRange, OnIndicator = onIndicator, TargetName = targetName, SimulatedHere = simulatedHere, What = Describe(creature.gameObject) };

            string verdict = inRange ? (onIndicator ? "in range and shown" : "in range but NOT shown") : (onIndicator ? "beyond range but still shown" : "near the range, not shown");
            Log.Info($"{TAG} {Describe(creature.gameObject)} is {verdict} on {cyclops.name}{CreatureDetails(creature.gameObject, cyclops)}");
        }

        scratch.Clear();
        foreach (int key in creatureStates.Keys)
        {
            if (!seen.Contains(key))
            {
                scratch.Add(key);
            }
        }
        foreach (int key in scratch)
        {
            string what = creatureStates[key].What;
            creatureStates.Remove(key);
            Log.Info($"{TAG} {what} left the surroundings of {cyclops.name} (beyond {listRange:F0} m, dead or unloaded)");
        }
    }

    private static void CheckPlayerDots(SubRoot cyclops, CyclopsSonarDisplay display)
    {
        if (!display)
        {
            return;
        }
        float units = ReadUnitsPerMetre(display);
        Transform hull = cyclops.transform;
        foreach (Shown entry in shown.Values)
        {
            if (!entry.Ping || !entry.Entity || !IsPlayerBody(entry.Entity))
            {
                continue;
            }
            int key = entry.Entity.GetInstanceID();
            Vector3 inHull = hull.InverseTransformPoint(entry.Entity.transform.position);
            PlayerDot dot = playerDots.TryGetValue(key, out PlayerDot known) ? known : playerDots[key] = new PlayerDot();
            if (Time.unscaledTime - dot.LastLoggedTime < PLAYER_LOG_MIN_INTERVAL ||
                (dot.LastLoggedTime > float.NegativeInfinity && Vector3.Distance(inHull, dot.LastLoggedHull) < PLAYER_MOVE_LOG_METRES))
            {
                continue;
            }
            dot.LastLoggedHull = inHull;
            dot.LastLoggedTime = Time.unscaledTime;

            Vector3 drawn = display.transform.InverseTransformPoint(entry.Ping.transform.position);
            Log.Info(string.Concat($"{TAG} dot of {entry.What}: stands at {inHull.ToString("F1")} in the hull, dot drawn at {drawn.ToString("F4")} on the display ",
                                   $"(hull position x scale = {(inHull * units).ToString("F4")})"));
        }
    }

    /// <summary>The parts of the display (to find the small Cyclops model the dots should sit in) and the size of the hull, both in the frames the dots are drawn in.</summary>
    private static void DumpParts(SubRoot cyclops, CyclopsSonarDisplay display)
    {
        StringBuilder text = new();
        int count = 0;
        foreach (Renderer renderer in display.GetComponentsInChildren<Renderer>(true))
        {
            if (renderer.GetComponentInParent<CyclopsHUDSonarPing>() || PathOf(renderer.transform, display.transform).Contains("NitroxTerrainHologram"))
            {
                continue;
            }
            if (count++ >= MAX_PARTS_LOGGED)
            {
                text.Append(" ...");
                break;
            }
            Bounds local = ToLocal(renderer.bounds, display.transform);
            text.Append($" | {PathOf(renderer.transform, display.transform)} ({renderer.GetType().Name}, {(renderer.enabled && renderer.gameObject.activeInHierarchy ? "on" : "off")}) center {local.center.ToString("F4")} size {local.size.ToString("F4")}");
        }
        Log.Info($"{TAG} parts of the indicator of {cyclops.name} (display frame, lossy scale {display.transform.lossyScale.x:F4}):{text}");

        bool any = false;
        Bounds hullBounds = default;
        foreach (Collider collider in cyclops.GetComponentsInChildren<Collider>())
        {
            if (collider.isTrigger || collider.GetComponentInParent<Vehicle>() || collider.GetComponentInParent<Player>() || collider.GetComponentInParent<RemotePlayerIdentifier>())
            {
                continue;
            }
            Bounds local = ToLocal(collider.bounds, cyclops.transform);
            if (any)
            {
                hullBounds.Encapsulate(local);
            }
            else
            {
                hullBounds = local;
                any = true;
            }
        }
        Log.Info($"{TAG} hull of {cyclops.name} (hull frame, from its colliders): center {hullBounds.center.ToString("F1")} size {hullBounds.size.ToString("F1")}");
    }

    private static Bounds ToLocal(Bounds world, Transform frame)
    {
        Vector3 min = world.min;
        Vector3 max = world.max;
        Bounds local = new(frame.InverseTransformPoint(min), Vector3.zero);
        for (int i = 1; i < 8; i++)
        {
            Vector3 corner = new((i & 1) == 0 ? min.x : max.x, (i & 2) == 0 ? min.y : max.y, (i & 4) == 0 ? min.z : max.z);
            local.Encapsulate(frame.InverseTransformPoint(corner));
        }
        return local;
    }

    private static string PathOf(Transform child, Transform root)
    {
        StringBuilder path = new(child.name);
        Transform current = child.parent;
        while (current && current != root)
        {
            path.Insert(0, '/').Insert(0, current.name);
            current = current.parent;
        }
        return path.ToString();
    }

    private static float ReadRange(CyclopsSonarDisplay display)
    {
        CyclopsHUDSonarPing ping = display && display.sonarPingObject ? display.sonarPingObject.GetComponent<CyclopsHUDSonarPing>() : null;
        return ping && ping.radarScanSize > 1f ? ping.radarScanSize : FALLBACK_RANGE;
    }

    private static float ReadUnitsPerMetre(CyclopsSonarDisplay display)
    {
        CyclopsHUDSonarPing ping = display && display.sonarPingObject ? display.sonarPingObject.GetComponent<CyclopsHUDSonarPing>() : null;
        return ping && ping.radarScanSize > 0.0001f ? ping.radarDisplaySize / ping.radarScanSize : 0f;
    }

    private static bool IsPlayerBody(GameObject entity)
    {
        return entity == Player.mainObject || entity.GetComponent<RemotePlayerIdentifier>();
    }

    private static bool IsSimulatedHere(GameObject entity)
    {
        return entity.TryGetNitroxId(out NitroxId id) && NitroxServiceLocator.LocateService<SimulationOwnership>().HasAnyLockType(id);
    }

    private static string Describe(GameObject entity)
    {
        if (entity == Player.mainObject)
        {
            return "the local player";
        }
        RemotePlayerIdentifier remote = entity.GetComponent<RemotePlayerIdentifier>();
        if (remote && remote.RemotePlayer != null)
        {
            return $"player {remote.RemotePlayer.PlayerName}";
        }
        TechType tech = CraftData.GetTechType(entity);
        string id = entity.TryGetNitroxId(out NitroxId nitroxId) ? nitroxId.ToString() : "no id";
        return $"{(tech != TechType.None ? tech.ToString() : entity.name)} {id}";
    }

    private static string CreatureDetails(GameObject entity, SubRoot cyclops)
    {
        if (!entity.GetComponent<Creature>())
        {
            return "";
        }
        AttackCyclops attack = entity.GetComponent<AttackCyclops>();
        string attackText;
        if (attack)
        {
            GameObject target = attack.currentTarget;
            string targetText = target ? (cyclops && target == cyclops.gameObject ? "this Cyclops" : target.name) : "nothing";
            attackText = $"Cyclops attack {(attack.enabled ? "on" : "off")} aims at {targetText}, aggressiveToNoise={attack.aggressiveToNoise.Value:F2}";
        }
        else
        {
            attackText = "no Cyclops attack";
        }
        return $" [{(IsSimulatedHere(entity) ? "simulated here" : "simulated by another player")}, {attackText}]";
    }
}

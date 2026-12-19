using System.Collections.Generic;
using Nitrox.Model.DataStructures;
using NitroxClient.GameLogic;
using NitroxClient.GameLogic.VehicleUpgrades;
using NitroxClient.MonoBehaviours.Cyclops;
using UnityEngine;

namespace NitroxClient.MonoBehaviours.Vehicles;

/// <summary>
/// Logging only ("[Prawn]"): watches one pilot in one Prawn Suit, the local player or the copy of another player, and writes where the pilot really is compared with the suit's seat
/// (<c>Vehicle.playerPosition</c>), and for the local pilot where the camera looks compared with the suit. Written for the bug of 14 December 2026: the view and the arms of the local pilot
/// pointed to the side of the suit while it walked forward, and the copies of the pilots were drawn outside the suit or under it.
/// It writes a line when the pilot gets in, one second later, five seconds later, whenever the list of problems changes (checked twice a second, never more than one line per check),
/// and a summary when the pilot gets out. It changes nothing, except that a local pilot's suit that still has the replicator of another player's driving is freed from it (see <see cref="CheckLocal" />).
/// </summary>
public class PrawnSeatWatch : MonoBehaviour
{
    public const string TAG = "[Prawn]";

    /// <summary>A view turned further than this (degrees) from the suit's forward is reported.</summary>
    private const float VIEW_TURN_LIMIT = 30f;

    /// <summary>A pilot whose root is further than this (meters) from the seat is reported.</summary>
    private const float SEAT_DISTANCE_LIMIT = 0.3f;

    /// <summary>A pilot whose root is turned further than this (degrees) from the seat is reported.</summary>
    private const float SEAT_TURN_LIMIT = 15f;

    private const float CHECK_PERIOD = 0.5f;

    private Exosuit exosuit;
    private RemotePlayer remote;
    private string who;
    private string suitId;
    private float startedAt;
    private float nextCheck;
    private bool loggedOneSecond;
    private bool loggedFiveSeconds;
    private string lastProblems = "";
    private float worstViewTurn;
    private float worstSeatDistance;
    private float worstSeatTurn;
    private int problemChanges;

    /// <summary>The local player got into this Prawn Suit.</summary>
    public static void WatchLocal(Exosuit exosuit)
    {
        Begin(exosuit, null);
    }

    /// <summary>Another player got into this Prawn Suit on this client.</summary>
    public static void WatchRemote(Exosuit exosuit, RemotePlayer remotePlayer)
    {
        Begin(exosuit, remotePlayer);
    }

    private static void Begin(Exosuit exosuit, RemotePlayer remotePlayer)
    {
        if (!exosuit)
        {
            return;
        }
        foreach (PrawnSeatWatch existing in exosuit.GetComponents<PrawnSeatWatch>())
        {
            if (existing.remote == remotePlayer)
            {
                Destroy(existing);
            }
        }
        PrawnSeatWatch watch = exosuit.gameObject.AddComponent<PrawnSeatWatch>();
        watch.exosuit = exosuit;
        watch.remote = remotePlayer;
        watch.who = remotePlayer == null ? "the local player" : $"{remotePlayer.PlayerName} (remote copy)";
        watch.suitId = exosuit.TryGetNitroxId(out NitroxId id) ? id.ToString() : "no id";
        watch.startedAt = Time.time;
        watch.nextCheck = Time.time + CHECK_PERIOD;
        Log.Info($"{TAG} {watch.who} got into {watch.suitId}: {watch.Describe(out _)}");
    }

    /// <summary>A movement packet of a remote player took his copy out of a vehicle (the copy of a pilot only leaves its vehicle like this when his game sends walking or swimming positions).</summary>
    public static void LogTakenOutByMovement(RemotePlayer remotePlayer, Vehicle vehicle, string packetKind)
    {
        if (remotePlayer == null || !vehicle)
        {
            return;
        }
        string vehicleId = vehicle.TryGetNitroxId(out NitroxId id) ? id.ToString() : "no id";
        string kind = vehicle is Exosuit ? "Prawn Suit" : vehicle is SeaMoth ? "Seamoth" : vehicle.GetType().Name;
        Log.Info($"{TAG} {remotePlayer.PlayerName} (remote copy) was taken out of the {kind} {vehicleId} by a {packetKind} packet of his");
    }

    private bool StillPiloting()
    {
        if (!exosuit)
        {
            return false;
        }
        if (remote == null)
        {
            return Player.main && Player.main.GetVehicle() == exosuit;
        }
        return remote.Body && remote.Vehicle == exosuit;
    }

    private void Update()
    {
        if (!StillPiloting())
        {
            Log.Info($"{TAG} {who} is out of {suitId} after {Time.time - startedAt:F1} s: worst view turn {worstViewTurn:F0} degrees, worst distance from the seat {worstSeatDistance:F2} m, worst turn from the seat {worstSeatTurn:F0} degrees, the problems changed {problemChanges} times; {WhereAfterExit()}");
            Destroy(this);
            return;
        }

        if (Time.time < nextCheck)
        {
            return;
        }
        nextCheck = Time.time + CHECK_PERIOD;

        if (remote == null)
        {
            CheckLocal();
        }

        string description = Describe(out string problems);
        float since = Time.time - startedAt;
        if (!loggedOneSecond && since >= 1f)
        {
            loggedOneSecond = true;
            lastProblems = problems;
            Log.Info($"{TAG} {who} in {suitId}, 1 s after getting in: {description}");
            return;
        }
        if (!loggedFiveSeconds && since >= 5f)
        {
            loggedFiveSeconds = true;
            lastProblems = problems;
            Log.Info($"{TAG} {who} in {suitId}, 5 s after getting in: {description}");
            return;
        }
        if (loggedOneSecond && problems != lastProblems)
        {
            lastProblems = problems;
            problemChanges++;
            Log.Info($"{TAG} {who} in {suitId}, {since:F1} s after getting in, the problems changed: {description}");
        }
    }

    /// <summary>Where the pilot is right after getting out, and whether the suit is docked (getting out of a suit docked in a Cyclops puts the player in the Cyclops).</summary>
    private string WhereAfterExit()
    {
        string docked = exosuit ? exosuit.docked.ToString() : "suit gone";
        if (remote == null)
        {
            Player player = Player.main;
            if (!player)
            {
                return $"suit docked {docked}";
            }
            string sub = player.currentSub ? player.currentSub.name : "none";
            Vector3 local = player.currentSub ? player.currentSub.transform.InverseTransformPoint(player.transform.position) : player.transform.position;
            return $"suit docked {docked}, the player is in sub {sub} at {local.ToString("F2")} ({(player.currentSub ? "hull-local" : "world")}), mode {player.GetMode()}";
        }
        string remoteSub = remote.SubRoot ? remote.SubRoot.name : "none";
        string body = remote.Body ? remote.Body.transform.position.ToString("F1") : "no body";
        return $"suit docked {docked}, the copy is in sub {remoteSub}, body world {body}";
    }

    /// <summary>
    /// <c>Exosuit.FixedUpdate</c> does not run while the suit has a <see cref="MovementReplicator" /> (<c>Exosuit_FixedUpdate_Patch</c>): that is right for the copy of a suit another player drives, but a
    /// replicator left on the suit the local player drives would stop the suit's own update. The replicator is taken off once, with a warning, when this client holds the suit's exclusive lock.
    /// </summary>
    private void CheckLocal()
    {
        MovementReplicator replicator = exosuit.GetComponent<MovementReplicator>();
        if (!replicator)
        {
            return;
        }
        bool exclusive = exosuit.TryGetNitroxId(out NitroxId id) && this.Resolve<SimulationOwnership>().HasExclusiveLock(id);
        if (exclusive)
        {
            Log.Warn($"{TAG} the local player drives {suitId} and holds its exclusive lock, but the suit still has a {replicator.GetType().Name}: it is taken off so that the suit's own update runs");
            Destroy(replicator);
        }
    }

    private string Describe(out string problems)
    {
        List<string> found = [];
        Transform seat = exosuit.playerPosition ? exosuit.playerPosition.transform : null;
        Transform pilot = remote == null ? (Player.main ? Player.main.transform : null) : (remote.Body ? remote.Body.transform : null);
        if (!seat || !pilot)
        {
            found.Add(!seat ? "the suit has no seat" : "the pilot has no body");
            problems = string.Join(", ", found);
            return $"problems: {problems}";
        }

        Vector3 offset = seat.InverseTransformPoint(pilot.position);
        float seatTurn = Quaternion.Angle(seat.rotation, pilot.rotation);
        string parent = pilot.parent ? pilot.parent.name : "none";
        bool parentIsSeat = pilot.parent == seat;
        worstSeatDistance = Mathf.Max(worstSeatDistance, offset.magnitude);
        worstSeatTurn = Mathf.Max(worstSeatTurn, seatTurn);
        if (!parentIsSeat)
        {
            found.Add("the pilot is not a child of the seat");
        }
        if (offset.magnitude > SEAT_DISTANCE_LIMIT)
        {
            found.Add("the pilot is away from the seat");
        }
        if (seatTurn > SEAT_TURN_LIMIT)
        {
            found.Add("the pilot is turned away from the seat");
        }

        Vector3 seatInSuit = exosuit.transform.InverseTransformPoint(seat.position);
        float seatTurnInSuit = Quaternion.Angle(exosuit.transform.rotation, seat.rotation);
        List<string> parts = [];
        parts.Add($"parent {parent}{(parentIsSeat ? " (the seat)" : "")}, pilot {offset.ToString("F2")} from the seat (seat-local), turned {seatTurn:F0} degrees from it; seat at {seatInSuit.ToString("F2")} in the suit, turned {seatTurnInSuit:F0} degrees from it");

        MovementReplicator replicator = exosuit.GetComponent<MovementReplicator>();
        parts.Add($"suit replicator {(replicator ? (replicator.enabled ? replicator.GetType().Name : $"{replicator.GetType().Name} (disabled)") : "none")}");

        if (remote == null)
        {
            Player player = Player.main;
            if (replicator)
            {
                found.Add("the suit still has a replicator");
            }
            Camera camera = MainCamera.camera;
            if (camera)
            {
                Vector3 look = exosuit.transform.InverseTransformDirection(camera.transform.forward);
                float viewYaw = Mathf.Atan2(look.x, look.z) * Mathf.Rad2Deg;
                worstViewTurn = Mathf.Max(worstViewTurn, Mathf.Abs(viewYaw));
                parts.Add($"view {viewYaw:F0} degrees from the suit's forward");
                if (Mathf.Abs(viewYaw) > VIEW_TURN_LIMIT)
                {
                    found.Add("the view is turned away from the suit");
                }
            }
            MainCameraControl cameraControl = MainCameraControl.main;
            if (cameraControl)
            {
                string offsetAngles = cameraControl.cameraOffsetTransform ? cameraControl.cameraOffsetTransform.localEulerAngles.ToString("F0") : "none";
                parts.Add($"camera control yaw {cameraControl.rotationX:F0} pitch {cameraControl.rotationY:F0}, offset angles {offsetAngles}");
            }
            Vector3 leftAim = exosuit.aimTargetLeft ? exosuit.aimTargetLeft.transform.localPosition : Vector3.zero;
            Vector3 rightAim = exosuit.aimTargetRight ? exosuit.aimTargetRight.transform.localPosition : Vector3.zero;
            parts.Add($"arm aims {leftAim.ToString("F1")} / {rightAim.ToString("F1")}");
            CyclopsMotor cyclopsMotor = player.GetComponent<CyclopsMotor>();
            string sub = player.currentSub ? player.currentSub.name : "none";
            parts.Add($"mode {player.GetMode()}, piloting flag {player.isPiloting}, sub {sub}, Cyclops motor {(cyclopsMotor ? (cyclopsMotor.enabled ? "on" : "off") : "none")}, rider {RiderBars.IsLocalRiding}");
        }
        else
        {
            string kinematic = remote.RigidBody ? remote.RigidBody.isKinematic.ToString() : "no rigidbody";
            string sub = remote.SubRoot ? remote.SubRoot.name : "none";
            parts.Add($"body world {pilot.position.ToString("F1")}, seat world {seat.position.ToString("F1")}, kinematic {kinematic}, pawn {(remote.Pawn != null ? "yes" : "no")}, sub {sub}, body replicator {(remote.MovementReplicator && remote.MovementReplicator.enabled ? "on" : "off")}");
        }

        problems = string.Join(", ", found);
        return $"{string.Join("; ", parts)}; problems: {(found.Count == 0 ? "none" : problems)}";
    }
}

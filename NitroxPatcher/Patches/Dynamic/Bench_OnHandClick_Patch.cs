using System.Reflection;
using NitroxClient.GameLogic;
using NitroxClient.GameLogic.Simulation;
using NitroxClient.MonoBehaviours.Gui.HUD;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Subnautica.Packets;

namespace NitroxPatcher.Patches.Dynamic;

public sealed partial class Bench_OnHandClick_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((Bench t) => t.OnHandClick(default(GUIHand)));
    private static bool skipPrefix;

    /// <summary>A player farther than this (meters) from the seat he is noted on no longer sits on it.</summary>
    private const float STALE_SEAT_DISTANCE = 2.5f;

    public static bool Prefix(Bench __instance, GUIHand hand)
    {
        if (skipPrefix)
        {
            return true;
        }

        if (!__instance.TryGetIdOrWarn(out NitroxId id))
        {
            return true;
        }

        if (!MaySitDown(__instance, id))
        {
            return false;
        }

        if (Resolve<SimulationOwnership>().HasExclusiveLock(id))
        {
            Log.Debug($"Already have an exclusive lock on the bench/chair: {id}");
            return true;
        }

        HandInteraction<Bench> context = new(__instance, hand);
        LockRequest<HandInteraction<Bench>> lockRequest = new(id, SimulationLockType.EXCLUSIVE, ReceivedSimulationLockResponse, context);

        Resolve<SimulationOwnership>().RequestSimulationLock(lockRequest);

        return false;
    }

    /// <summary>
    ///     A player sits on one seat at a time: not while he sits (stand up first, also to change to another seat of the same wide bench), not during a sit-down or stand-up, and not on a bench
    ///     that is still being built. Sitting down a second time left the first seat taken for the others (its lock was never given back) and the body in a wrong pose.
    /// </summary>
    private static bool MaySitDown(Bench bench, NitroxId id)
    {
        LocalPlayer localPlayer = Resolve<LocalPlayer>();
        if (localPlayer.IsSeated)
        {
            Bench seat = localPlayer.SeatedBench;
            bool seatGone = !seat;
            bool farFromSeat = !seatGone && Player.main && (Player.main.transform.position - seat.transform.position).sqrMagnitude > STALE_SEAT_DISTANCE * STALE_SEAT_DISTANCE;
            if (!seatGone && !farFromSeat)
            {
                Log.Info($"[Chairs] sit down on {bench.name} {id} refused: already sitting on {seat.name} {localPlayer.SeatedBenchId}, stand up first");
                return false;
            }

            // The seat he sat on is gone (a wide bench is split into its seats once it is built, the bench he sat on during the build with it), or he is far away from it (he left it in a
            // way that did not stand him up here): it is given back, then he may sit again. Without this he could never sit down again in this session.
            NitroxId staleSeat = localPlayer.SeatedBenchId;
            Log.Info($"[Chairs] the seat {staleSeat} {(seatGone ? "is gone from under the player" : "is far away from the player")}, given back before sitting down on {bench.name} {id}");
            localPlayer.BroadcastBenchChanged(staleSeat, BenchChanged.BenchChangeState.UNSET);
            Resolve<SimulationOwnership>().RequestSimulationLock(staleSeat, SimulationLockType.TRANSIENT);
        }

        if (Player.main && Player.main.cinematicModeActive)
        {
            Log.Info($"[Chairs] sit down on {bench.name} {id} refused: the player is in a cinematic (sitting down, standing up or another one)");
            return false;
        }

        Constructable constructable = bench.GetComponentInParent<Constructable>();
        if (constructable && !constructable.constructed)
        {
            Log.Info($"[Chairs] sit down on {bench.name} {id} refused: it is not fully built yet");
            return false;
        }

        return true;
    }

    private static void ReceivedSimulationLockResponse(NitroxId id, bool lockAcquired, HandInteraction<Bench> context)
    {
        Bench bench = context.Target;
        if (!bench)
        {
            // The seat went away while the lock was asked for (a wide bench split into its seats): nothing to sit on, the lock is given back
            Log.Info($"[Chairs] sit down on {id}: the seat is gone, {(lockAcquired ? "its lock is given back" : "refused anyway")}");
            if (lockAcquired)
            {
                Resolve<SimulationOwnership>().RequestSimulationLock(id, SimulationLockType.TRANSIENT);
            }
            return;
        }

        // [Chairs]: who sits where, and whether the chair was free; a chair stays taken until its exclusive lock is given up when the player stands (Bench_ExitSittingMode_Patch)
        Constructable constructable = bench.GetComponentInParent<Constructable>();
        Log.Info($"[Chairs] sit down on {bench.name} {id}{(constructable && !constructable.constructed ? " (not fully built here)" : "")}: {(lockAcquired ? "the chair is free, sitting down" : "another player has it, refused")}");

        if (lockAcquired && !MaySitDown(bench, id))
        {
            // He sat down somewhere else while this lock was on its way (two clicks): this seat is given back at once
            Resolve<SimulationOwnership>().RequestSimulationLock(id, SimulationLockType.TRANSIENT);
            return;
        }

        if (lockAcquired)
        {
            skipPrefix = true;
            bench.OnHandClick(context.GuiHand);
            Resolve<LocalPlayer>().BroadcastBenchChanged(id, BenchChanged.BenchChangeState.SITTING_DOWN, bench);
            skipPrefix = false;
        }
        else
        {
            bench.gameObject.AddComponent<DenyOwnershipHand>();
            bench.isValidHandTarget = false;
        }
    }
}

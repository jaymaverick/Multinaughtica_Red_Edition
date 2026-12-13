using System.Collections;
using Nitrox.Model.Core;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Subnautica.DataStructures.GameLogic;
using Nitrox.Model.Subnautica.Packets;
using NitroxClient.GameLogic;
using NitroxClient.GameLogic.Drone;
using NitroxClient.GameLogic.Navigator;
using NitroxClient.GameLogic.VehicleUpgrades;
using UnityEngine;
using UWE;

namespace NitroxClient.MonoBehaviours.Cyclops;

/// <summary>Marks the <c>MapRoomScreen</c> that the bay flies the drone from (the game's screen code skips it: it has no scanner room and no list of cameras).</summary>
public class DroneScreenMarker : MonoBehaviour
{
}

/// <summary>
/// The drone bay of a Cyclops with the Cyclops Drone Bay module (docs/coop/VEHICLE_UPGRADES.md, feature group 3, station 4): the left screen of the vehicle bay terminal (<see cref="DroneTerminalScreen" />), whose
/// bubble launches a Scout Drone. A launch costs the Cyclops energy (paid by the client that simulates the Cyclops), the drone flies for a set time with a countdown on its screen and then self-destructs; the
/// next one waits for a cooldown. The pilot leaves the console (the game's exit key) and the drone self-destructs at once. It cannot dock and is nobody's item. One component on every real Cyclops (added by
/// <c>SubRoot_Start_Drone_Patch</c>); the screen on the terminal exists while the module is in.
/// <para>
/// With other players: who flies the drone of a Cyclops, for how long, and the cooldown are the server's (<see cref="DroneSeats" />). Every client makes its own copy of a drone that flies (the game's camera drone
/// with <see cref="ScoutDrone" />, no entity) at the launch point, and removes it with a flash when the server says it ended; the pilot's copy is flown with the game's own control, the others follow its poses.
/// </para>
/// </summary>
public class DroneBay : MonoBehaviour
{
    private const string LAUNCH_NAME = "NitroxDroneLaunch";
    private const string SCREEN_NAME = "NitroxDroneScreen";
    private const float POLL_SECONDS = 0.25f;

    /// <summary>How long the pilot's client waits for the drone's local battery before it gives the control anyway (seconds).</summary>
    private const float BATTERY_WAIT_SECONDS = 3f;

    /// <summary>The flash of a drone that ends: its light reaches this far (metres). It hurts nothing.</summary>
    private const float BURST_RADIUS = 12f;

    /// <summary>How far the body may be from the place where the terminal was used before it is put back (metres).</summary>
    private const float BODY_TOLERANCE = 0.05f;

    private enum State
    {
        Idle,
        Requesting,
        Launching,
        Flying
    }

#if DEBUG
    /// <summary>Debug (the live check): moves the launch point in the hull's frame; zero in play.</summary>
    public static Vector3 DebugNudge { get; set; }
#endif

    private SubRoot subRoot;
    private NitroxId cyclopsId;
    private DroneTerminalScreen terminalScreen;
    private bool terminalFailed;
    private int terminalTries;
    private Transform launchRoot;
    private MapRoomScreen screen;
    private ScoutDrone drone;
    private SessionId droneSession;
    private bool spawning;
    private int spawnGeneration;
    private State state;
    private float requestedAt;
    private float nextPoll;
    private bool warned;
    private Vector3 standLocal;
    private bool standKnown;
    private float standLoggedAt = -100f;
    private DroneCountdown countdown;

    /// <summary>The bay whose drone this client flies, if any.</summary>
    public static DroneBay Current { get; private set; }

    public SubRoot SubRoot => subRoot;

    /// <summary>This client's copy of the drone that flies now (null when none flies, or it is still being made).</summary>
    public ScoutDrone Drone => drone;

    public bool IsOperating => state == State.Flying;

    /// <summary>The Cyclops' entity id (null until it has one).</summary>
    public NitroxId CyclopsId
    {
        get
        {
            TryGetCyclopsId(out NitroxId id);
            return id;
        }
    }

    /// <summary>Where a drone is launched, in the world: outside the port flank, clear of the hull. The distance of the drone's signal is measured from here.</summary>
    public Vector3 LaunchPosition => launchRoot ? launchRoot.position : transform.TransformPoint(Nudged(DroneLayout.LaunchPoint));

    private bool TryGetCyclopsId(out NitroxId id)
    {
        if (cyclopsId == null && subRoot)
        {
            subRoot.TryGetNitroxId(out cyclopsId);
        }
        id = cyclopsId;
        return id != null;
    }

    /// <summary>The bay of the Cyclops with this id, on this client (null when the Cyclops is not loaded here).</summary>
    public static DroneBay Find(NitroxId cyclopsId)
    {
        return cyclopsId != null && NitroxEntity.TryGetObjectFrom(cyclopsId, out GameObject cyclops) && cyclops.TryGetComponent(out DroneBay bay) ? bay : null;
    }

    private void Awake()
    {
        subRoot = GetComponent<SubRoot>();
        DroneSeats.Subscribe();
    }

    private void OnEnable()
    {
        DroneSeats.Launched += OnLaunched;
        DroneSeats.Denied += OnDenied;
        DroneSeats.Released += OnReleased;
    }

    private void OnDisable()
    {
        DroneSeats.Launched -= OnLaunched;
        DroneSeats.Denied -= OnDenied;
        DroneSeats.Released -= OnReleased;
    }

    private void OnDestroy()
    {
        Exit(true);
        RemoveDrone(false, "the Cyclops is gone on this client");
        terminalScreen?.Destroy();
        terminalScreen = null;
    }

    private void Update()
    {
        if (state == State.Requesting && Time.unscaledTime - requestedAt > ScoutDroneRules.REQUEST_TIMEOUT_SECONDS)
        {
            // The server did not answer: no launch is held for this client (a launch that comes later is ended at once)
            DroneSeats.CancelPending(cyclopsId);
            state = State.Idle;
            ErrorMessage.AddMessage("The drone bay did not answer");
        }
        if (state == State.Flying)
        {
            UpdateOperating();
        }
        if (Time.unscaledTime < nextPoll)
        {
            return;
        }
        nextPoll = Time.unscaledTime + POLL_SECONDS;
        Refresh();
    }

    // ---- the parts

    private static Vector3 Nudged((float X, float Y, float Z) position)
    {
        Vector3 result = new(position.X, position.Y, position.Z);
#if DEBUG
        result += DebugNudge;
#endif
        return result;
    }

    /// <summary>The screen on the terminal exists while the module is in; the copy of the drone exists while the server says one flies.</summary>
    private void Refresh()
    {
        bool available = DroneStation.IsAvailable(subRoot);
        // The marks of the drone's pilot are for the whole crew: the HUD pings of this Cyclops' drone marks are made and shown to every player, aboard or not
        if (TryGetCyclopsId(out NitroxId marksCyclopsId))
        {
            NavMarks.SyncDroneMarks(marksCyclopsId, VehicleUpgradeSettings.Enabled && VehicleUpgradeSettings.Received);
        }
        if (available && terminalScreen == null && !terminalFailed)
        {
            // (the terminal may not be set up in the first moments of a Cyclops: a few tries, a second apart, before it is given up)
            terminalScreen = DroneTerminalScreen.TryBuild(subRoot, subRoot.name, LaunchFromTerminal);
            terminalTries++;
            terminalFailed = terminalScreen == null && terminalTries >= 20;
        }
        if (!launchRoot)
        {
            BuildLaunchPoint();
        }
        launchRoot.localPosition = Nudged(DroneLayout.LaunchPoint);
        terminalScreen?.SetVisible(available);
        if (available && TryGetCyclopsId(out NitroxId powerCyclopsId))
        {
            DroneSeats.ReportPower(powerCyclopsId, subRoot);
        }
        SyncDroneWithServer();
        if (terminalScreen != null && terminalScreen.Exists && available)
        {
            ShowOnTerminal();
        }
        if (!available && state != State.Idle)
        {
            // the module went out (or the upgrades were switched off): the drone self-destructs
            Exit(true);
        }
    }

    private void BuildLaunchPoint()
    {
        GameObject root = new(LAUNCH_NAME);
        root.transform.SetParent(transform, false);
        root.transform.localPosition = Nudged(DroneLayout.LaunchPoint);
        // outward (port): a drone that is launched noses away from the hull
        root.transform.localRotation = Quaternion.LookRotation(Vector3.right, Vector3.up);

        // The screen the drone is flown from (its position is where the signal is measured from)
        GameObject screenObject = new(SCREEN_NAME);
        screenObject.transform.SetParent(root.transform, false);
        screenObject.AddComponent<DroneScreenMarker>();
        screen = screenObject.AddComponent<MapRoomScreen>();
        launchRoot = root.transform;
        Log.Info($"[VehicleUpgrades] drone bay: launch point of {subRoot.name} at hull-local {root.transform.localPosition:F2}");
    }

    // ---- the copy of the drone, as the server says

    /// <summary>
    /// This client has a copy of the drone of this Cyclops exactly while the server says that one flies: a copy is made at the launch point when one flies and there is none (the launch, or this client joined or
    /// loaded the Cyclops while one flies), and a copy is removed with a flash when none flies any more.
    /// </summary>
    private void SyncDroneWithServer()
    {
        if (!TryGetCyclopsId(out NitroxId id))
        {
            return;
        }
        bool flies = DroneSeats.TryGetOperator(id, out DroneSeats.Seat seat);
        if (flies && drone && droneSession != seat.Session)
        {
            // another flight than the one this copy is of (a quick end and a new launch): the old copy goes
            RemoveDrone(true, "a new drone was launched");
        }
        if (flies && !drone && !spawning)
        {
            bool mine = seat.Session == DroneSeats.LocalSession;
            if (mine && state != State.Launching)
            {
                // A launch that this client does not wait for (it timed out, the player moved on, or this client restarted the bay): it ends at once
                Log.Info($"[VehicleUpgrades] drone bay: the server says this player flies the drone of {subRoot.name}, but nobody here waits for it: ended");
                DroneSeats.Leave(id);
                return;
            }
            StartCoroutine(SpawnDrone(id, seat.Session, mine));
        }
        else if (!flies && (drone || spawning))
        {
            if (state == State.Flying || state == State.Launching)
            {
                Exit(false);
            }
            RemoveDrone(true, "the server says it ended");
        }
    }

    /// <summary>Makes this client's copy of the drone: the game's camera drone, without an id, switched on only once it is a Scout Drone, full and whole, and placed at the launch point.</summary>
    private IEnumerator SpawnDrone(NitroxId id, SessionId pilot, bool mine)
    {
        spawning = true;
        int generation = ++spawnGeneration;
        CoroutineTask<GameObject> task = CraftData.GetPrefabForTechTypeAsync(TechType.MapRoomCamera, false);
        yield return task;
        GameObject prefab = task.GetResult();
        if (generation != spawnGeneration || !this)
        {
            yield break;
        }
        spawning = false;
        if (!prefab || !DroneSeats.TryGetOperator(id, out DroneSeats.Seat seat) || seat.Session != pilot)
        {
            Log.Info($"[VehicleUpgrades] drone bay: no copy of the drone of {subRoot.name} made ({(prefab ? "it ended meanwhile" : "the camera drone's prefab is missing")})");
            if (mine && state == State.Launching)
            {
                state = State.Idle;
                if (!prefab)
                {
                    DroneSeats.Leave(id);
                }
            }
            yield break;
        }

        // made under a switched-off holder, so that the game's own Awake and Start run once the drone is a Scout Drone
        GameObject holder = new("NitroxDroneHolder");
        holder.SetActive(false);
        GameObject copy = Instantiate(prefab, holder.transform, false);
        copy.name = $"NitroxScoutDrone ({subRoot.name})";
        // no part of the world: it is not streamed, saved or sent
        if (copy.TryGetComponent(out LargeWorldEntity worldEntity))
        {
            DestroyImmediate(worldEntity);
        }
        ScoutDrone scout = copy.AddComponent<ScoutDrone>();
        scout.Setup(this, id, mine);
        MapRoomCamera camera = copy.GetComponent<MapRoomCamera>();
        if (camera && camera.pickupAble)
        {
            camera.pickupAble.isPickupable = false;
        }
        copy.transform.SetParent(null, false);
        copy.transform.SetPositionAndRotation(LaunchPosition, launchRoot ? launchRoot.rotation : transform.rotation);
        Destroy(holder);
        if (camera)
        {
            MapRoomCameraBatteries.InstallLocalDefault(camera, false);
        }
        drone = scout;
        droneSession = pilot;
        warned = false;
        Log.Info($"[VehicleUpgrades] drone bay: a copy of the drone of {subRoot.name} is out at {LaunchPosition:F0} ({(mine ? "this player flies it" : $"{seat.Name} flies it")})");
        if (mine && state == State.Launching)
        {
            StartCoroutine(TakeControlWhenCharged(scout));
        }
    }

    /// <summary>The game gives the control of a camera drone only with some charge (in a mode that needs power): the drone's local battery comes a frame or two after the copy, so the control waits for it.</summary>
    private IEnumerator TakeControlWhenCharged(ScoutDrone scout)
    {
        float since = Time.unscaledTime;
        while (scout && scout.Camera && GameModeUtils.RequiresPower() && (!scout.Camera.energyMixin || scout.Camera.energyMixin.charge <= 0f) && Time.unscaledTime - since < BATTERY_WAIT_SECONDS)
        {
            yield return null;
        }
        if (state != State.Launching || !scout || drone != scout)
        {
            yield break;
        }
        if (!CanBeginFlight(out string why))
        {
            Log.Info($"[VehicleUpgrades] drone bay: the drone was launched but is not wanted any more: {why}");
            state = State.Idle;
            DroneSeats.Leave(cyclopsId);
            yield break;
        }
        BeginFlight();
    }

    /// <summary>Removes this client's copy of the drone; with <paramref name="burst" /> it self-destructs with a flash (that hurts nothing) where it is.</summary>
    private void RemoveDrone(bool burst, string why)
    {
        spawnGeneration++;
        spawning = false;
        if (!drone)
        {
            drone = null;
            return;
        }
        Vector3 where = drone.transform.position;
        Log.Info($"[VehicleUpgrades] drone bay: the drone of {(subRoot ? subRoot.name : "a Cyclops")} self-destructs at {where:F0}: {why}");
        if (burst)
        {
            DroneBurstEffect.Play(where, BURST_RADIUS);
        }
        Destroy(drone.gameObject);
        drone = null;
    }

    /// <summary>A pose of the drone of this Cyclops from its pilot (<see cref="CyclopsDronePose" />).</summary>
    public void OnPose(CyclopsDronePose pose)
    {
        if (drone && !drone.LocalOperator)
        {
            drone.OnPose(pose.Position.ToUnity(), pose.Rotation.ToUnity(), pose.LightsOn);
        }
    }

    // ---- the screen on the terminal

    private string StatusText(NitroxId id)
    {
        if (DroneSeats.TryGetOperator(id, out _))
        {
            return $"drone out, {Mathf.CeilToInt(DroneSeats.SecondsLeft(id))} s";
        }
        float cooldown = DroneSeats.CooldownLeft(id);
        if (cooldown > 0f && (DroneSeats.IsCooldownFrozen(id) || !HasLaunchPower()))
        {
            return $"no power, next drone in {Mathf.CeilToInt(cooldown)} s";
        }
        if (!HasLaunchPower())
        {
            return "no power";
        }
        if (cooldown > 0f)
        {
            return $"next drone in {Mathf.CeilToInt(cooldown)} s";
        }
        return state == State.Requesting || state == State.Launching ? "launching" : "ready";
    }

    /// <summary>
    /// Whether the Cyclops' cells hold what a launch costs, as this client sees them (creative mode: always). While they do not, the terminal reads "no power" in place of the wait for the next
    /// drone, and the launch is not asked for; the server's wait still runs, so the launch is ready as soon as the power is back if the wait is over by then.
    /// </summary>
    private bool HasLaunchPower()
    {
        PowerRelay relay = subRoot ? subRoot.powerRelay : null;
        return ScoutDroneRules.CanPayLaunch(VehicleUpgradeSettings.DroneLaunchEnergy, relay ? relay.GetPower() : 0f, GameModeUtils.RequiresPower());
    }

    /// <summary>The cost of a launch as the helm shows power: a share of a full Cyclops ("5%"), or the energy when the capacity is not known.</summary>
    private string LaunchCostText()
    {
        PowerRelay relay = subRoot ? subRoot.powerRelay : null;
        int percent = ScoutDroneRules.LaunchPercent(VehicleUpgradeSettings.DroneLaunchEnergy, relay ? relay.GetMaxPower() : 0f);
        return percent >= 0 ? $"{percent}%" : $"{Mathf.RoundToInt(VehicleUpgradeSettings.DroneLaunchEnergy)} energy";
    }

    /// <summary>What the left screen shows (called with every refresh of the bay).</summary>
    private void ShowOnTerminal()
    {
        if (!TryGetCyclopsId(out NitroxId id))
        {
            return;
        }
        string pilot = DroneSeats.TryGetOperator(id, out DroneSeats.Seat seat) ? seat.Name : string.Empty;
        float cooldown = DroneSeats.CooldownLeft(id);
        bool hasPower = HasLaunchPower();
        bool canLaunch = state == State.Idle && string.IsNullOrEmpty(pilot) && cooldown <= 0f && hasPower && !DroneSeats.IsCooldownFrozen(id);
        string hover = Language.main.Get("Nitrox_DroneConsoleLaunch");
        string hint = string.Format(Language.main.Get("Nitrox_DroneConsoleLaunchHint"), LaunchCostText(), Mathf.RoundToInt(VehicleUpgradeSettings.DroneLifetimeSeconds));
        if (!string.IsNullOrEmpty(pilot))
        {
            hint = seat.Session == DroneSeats.LocalSession ? Language.main.Get("Nitrox_DroneConsoleFlying") : string.Format(Language.main.Get("Nitrox_DroneConsoleOccupied"), pilot);
        }
        else if (!hasPower || DroneSeats.IsCooldownFrozen(id))
        {
            hint = string.Format(Language.main.Get("Nitrox_DroneConsoleNoPower"), LaunchCostText());
            if (cooldown > 0f)
            {
                hint += string.Format(Language.main.Get("Nitrox_DroneConsoleFrozen"), Mathf.CeilToInt(cooldown));
            }
        }
        else if (cooldown > 0f)
        {
            hint = string.Format(Language.main.Get("Nitrox_DroneConsoleCooldown"), Mathf.CeilToInt(cooldown));
        }
        terminalScreen.Show(StatusText(id), pilot, canLaunch, hover, hint);
    }

    /// <summary>The launch bubble on the left screen of the terminal was clicked.</summary>
    public void LaunchFromTerminal()
    {
        if (state != State.Idle)
        {
            return;
        }
        if (TryGetCyclopsId(out NitroxId id))
        {
            if (DroneSeats.IsTakenByOther(id) && DroneSeats.TryGetOperator(id, out DroneSeats.Seat seat))
            {
                ErrorMessage.AddMessage($"{seat.Name} is flying the Scout Drone");
                return;
            }
            if (!HasLaunchPower() || DroneSeats.IsCooldownFrozen(id))
            {
                ErrorMessage.AddMessage(string.Format(Language.main.Get("Nitrox_DroneConsoleNoPower"), LaunchCostText()));
                return;
            }
            float cooldown = DroneSeats.CooldownLeft(id);
            if (cooldown > 0f)
            {
                ErrorMessage.AddMessage($"The next Scout Drone is ready in {Mathf.CeilToInt(cooldown)} s");
                return;
            }
        }
        Launch();
    }

    /// <summary>What the console did with one click (kept for the live check, which cannot aim at a bubble).</summary>
    public void UseConsole()
    {
        LaunchFromTerminal();
    }

    public bool CanLaunch(out string why)
    {
        why = null;
        Player player = Player.main;
        if (!subRoot || subRoot.subDestroyed)
        {
            why = "the Cyclops is destroyed";
        }
        else if (!DroneStation.IsAvailable(subRoot))
        {
            why = "the Cyclops has no Cyclops Drone Bay, or the vehicle upgrades are off";
        }
        else if (state != State.Idle || GunnerConsole.AnyConsoleOpen || (Current && Current != this))
        {
            why = "a console is open already";
        }
        else if (!player || player.currentSub != subRoot)
        {
            why = "the player is not aboard this Cyclops";
        }
        else if (!player.IsAlive() || player.GetMode() != Player.Mode.Normal || player.cinematicModeActive)
        {
            why = "the player is busy (dead, at the helm, in a cinematic or a vehicle)";
        }
        else if (!TryGetCyclopsId(out _))
        {
            why = "the Cyclops has no id yet";
        }
        return why == null;
    }

    /// <summary>The player pressed launch: ask the server. The drone flies when the server says it was launched (and paid).</summary>
    public void Launch()
    {
        if (!CanLaunch(out string why))
        {
            Log.Info($"[VehicleUpgrades] drone bay: cannot launch now: {why}");
            ErrorMessage.AddMessage("The drone bay cannot be used now");
            return;
        }
        state = State.Requesting;
        requestedAt = Time.unscaledTime;
        DroneSeats.Request(cyclopsId);
        Log.Info($"[VehicleUpgrades] drone bay: asked the server to launch the drone of {subRoot.name}");
    }

    private void OnLaunched(CyclopsDroneSeat packet)
    {
        if (cyclopsId == null || !cyclopsId.Equals(packet.CyclopsId))
        {
            return;
        }
        if (packet.SessionId == DroneSeats.LocalSession && state == State.Requesting)
        {
            string cost = DroneSeats.LaunchCostMessage(packet);
            if (cost != null)
            {
                ErrorMessage.AddMessage(cost);
            }
            if (!CanBeginFlight(out string why))
            {
                // The player moved on while the server was answering: the drone ends at once (SyncDroneWithServer tells the server)
                Log.Info($"[VehicleUpgrades] drone bay: the drone was launched but is not wanted any more: {why}");
                state = State.Idle;
            }
            else
            {
                state = State.Launching;
            }
        }
        Refresh();
    }

    private bool CanBeginFlight(out string why)
    {
        why = null;
        Player player = Player.main;
        if (!subRoot || subRoot.subDestroyed || !DroneStation.IsAvailable(subRoot))
        {
            why = "the bay is out";
        }
        else if (!player || !player.IsAlive() || player.currentSub != subRoot || player.GetMode() != Player.Mode.Normal)
        {
            why = "the player is gone, dead or busy";
        }
        return why == null;
    }

    private void OnDenied(CyclopsDroneSeat packet)
    {
        if (state == State.Requesting && cyclopsId != null && cyclopsId.Equals(packet.CyclopsId))
        {
            state = State.Idle;
            ErrorMessage.AddMessage(DroneSeats.DeniedText(packet));
            Log.Info($"[VehicleUpgrades] drone bay: the launch was refused: {packet.Reason}");
        }
    }

    private void OnReleased(CyclopsDroneSeat packet)
    {
        if (cyclopsId == null || !cyclopsId.Equals(packet.CyclopsId))
        {
            return;
        }
        if ((state == State.Flying || state == State.Launching) && packet.SessionId == DroneSeats.LocalSession)
        {
            string text = DroneSeats.ReleasedText(packet);
            if (!string.IsNullOrEmpty(text))
            {
                ErrorMessage.AddMessage(text);
            }
            Log.Info($"[VehicleUpgrades] drone bay: the server ended this player's drone ({packet.Reason})");
            Exit(false);
        }
        Refresh();
    }

    /// <summary>The drone is this player's: fly it with the game's own control, from the screen at the launch point.</summary>
    private void BeginFlight()
    {
        MapRoomCamera camera = drone.Camera;
        // the body stays where the player used the terminal (the game's control takes the camera away from the body, and the body must not go with anything): its place in the hull's frame is kept
        standLocal = transform.InverseTransformPoint(Player.main.transform.position);
        standKnown = true;
        screen.currentCamera = camera;
        camera.ControlCamera(screen);
        drone.HideOwnModel();
        drone.ConfigureFlightBody();
        InputHandlerStack.main.Push(screen);
        state = State.Flying;
        Current = this;
        countdown = DroneCountdown.Show();
        Log.Info($"[VehicleUpgrades] drone bay: {LocalName()} flies the Scout Drone of {subRoot.name}, {Mathf.CeilToInt(DroneSeats.SecondsLeft(cyclopsId))} s; the body stays at hull-local {standLocal:F2}");
    }

    private static string LocalName() => NitroxServiceLocator.LocateService<LocalPlayer>().PlayerName ?? string.Empty;

    private void LateUpdate()
    {
        if (state == State.Flying)
        {
            KeepBodyAtTheTerminal();
        }
    }

    /// <summary>
    /// The player's body is at the place where the terminal was used, in the hull's frame, whatever else moves it while the drone flies (it was found in the middle of the ship, in the decoy launcher room, instead): every
    /// frame it is put back when it has moved, and the pawn that walks the player through the virtual Cyclops is told where the body is, so that nothing writes the old place back. The others see the body where it
    /// stands, because the movement broadcast reads its transform.
    /// </summary>
    private void KeepBodyAtTheTerminal()
    {
        Player player = Player.main;
        if (!standKnown || !player || player.currentSub != subRoot)
        {
            return;
        }
        Vector3 wanted = transform.TransformPoint(standLocal);
        float drift = Vector3.Distance(player.transform.position, wanted);
        if (drift <= BODY_TOLERANCE)
        {
            return;
        }
        if (Time.unscaledTime - standLoggedAt > 5f)
        {
            standLoggedAt = Time.unscaledTime;
            Log.Info($"[VehicleUpgrades] drone bay: the body had moved {drift:F2} m from the terminal while the drone flies: put back at hull-local {standLocal:F2}");
        }
        player.transform.position = wanted;
        if (player.TryGetComponent(out CyclopsMotor motor) && motor.Pawn != null)
        {
            motor.Pawn.SetReference();
        }
        // The camera rig hangs on the body: it went along with it, and the game's own placing of it at the drone (the end of MapRoomCamera.HandleInput, earlier in this frame) is undone. Done again, so
        // that the view is exactly the drone's (an earlier build showed the drone's own top and rear in its view).
        if (drone && drone.Camera && drone.Camera.active && SNCameraRoot.main)
        {
            SNCameraRoot.main.transform.SetPositionAndRotation(drone.transform.position, drone.transform.rotation);
        }
    }

    private void UpdateOperating()
    {
        // The game's own exit (the exit key, the death of the player) ends the control: the drone self-destructs
        if (!drone || !drone.Camera || !drone.Camera.active)
        {
            Log.Info("[VehicleUpgrades] drone bay: the pilot left the console: the drone self-destructs");
            FinishOperating(true);
            RemoveDrone(true, "the pilot left the console");
            return;
        }
        float left = DroneSeats.SecondsLeft(cyclopsId);
        countdown?.Set(left, left <= ScoutDroneRules.WARNING_SECONDS);
        if (!warned && left <= ScoutDroneRules.WARNING_SECONDS)
        {
            warned = true;
            ErrorMessage.AddMessage($"Scout Drone: {Mathf.CeilToInt(left)} s of signal left");
            Log.Info($"[VehicleUpgrades] drone bay: {Mathf.CeilToInt(left)} s left: warned");
        }
        if (left <= 0f)
        {
            Log.Info("[VehicleUpgrades] drone bay: the time is up: the drone self-destructs");
            ErrorMessage.AddMessage("Scout Drone: signal lost");
            Exit(true, CyclopsDroneSeatReason.TimeUp);
            return;
        }
        // The keys the game's drone does not use: the left hand button marks what the view is aimed at, reload marks it as the other kind of mark
        bool mark = GameInput.GetButtonDown(GameInput.Button.LeftHand);
        bool markOther = GameInput.GetButtonDown(GameInput.Button.Reload);
        if (mark || markOther)
        {
            DroneMarker.TryMark(this, markOther, out string markMessage);
            if (markMessage != null)
            {
                ErrorMessage.AddMessage(markMessage);
            }
        }
    }

    /// <summary>Ends this player's drone, whatever the reason (the time is up, module out, Cyclops gone, the server ended it): the control ends and the drone self-destructs. Safe to call at any time and more than once.</summary>
    public void Exit(bool tellServer, CyclopsDroneSeatReason reason = CyclopsDroneSeatReason.Left)
    {
        if (state == State.Idle)
        {
            return;
        }
        if (state == State.Requesting)
        {
            DroneSeats.CancelPending(cyclopsId);
            state = State.Idle;
            return;
        }
        MapRoomCamera camera = drone ? drone.Camera : null;
        if (state == State.Flying && camera && camera.active)
        {
            // the control hands the body back where it stands now: that is the terminal
            KeepBodyAtTheTerminal();
            camera.FreeCamera(true);
            camera.ExitLockedMode(true);
        }
        FinishOperating(tellServer, reason);
        RemoveDrone(true, reason == CyclopsDroneSeatReason.TimeUp ? "its time is up" : "the flight ended");
    }

    private void FinishOperating(bool tellServer, CyclopsDroneSeatReason reason = CyclopsDroneSeatReason.Left)
    {
        if (state == State.Idle)
        {
            return;
        }
        standKnown = false;
        countdown?.Hide();
        countdown = null;
        state = State.Idle;
        if (Current == this)
        {
            Current = null;
            Log.Info($"[VehicleUpgrades] drone bay: the control of the Scout Drone of {(subRoot ? subRoot.name : "a destroyed Cyclops")} ended");
        }
        if (tellServer && cyclopsId != null)
        {
            DroneSeats.Leave(cyclopsId, reason);
        }
    }
}

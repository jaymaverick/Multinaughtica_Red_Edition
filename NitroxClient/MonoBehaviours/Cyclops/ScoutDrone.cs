using System.Collections.Generic;
using Nitrox.Model.Core;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Subnautica.DataStructures.GameLogic;
using Nitrox.Model.Subnautica.Packets;
using NitroxClient.Communication.Abstract;
using NitroxClient.GameLogic;
using NitroxClient.GameLogic.VehicleUpgrades;
using UnityEngine;

namespace NitroxClient.MonoBehaviours.Cyclops;

/// <summary>
/// The Scout Drone (docs/coop/VEHICLE_UPGRADES.md, feature group 3, station 4): a copy of the game's camera drone (<c>MapRoomCamera</c>) that the drone bay of a Cyclops launches for a set time. It is no entity of the
/// world and no item: every client makes its own copy when the server says that a drone was launched and removes it when the server says that it ended (<see cref="DroneBay" />). This component is what the patches
/// of the station look for: a camera without it is a scanner room's camera and is left alone.
/// <list type="bullet">
/// <item>On the pilot's client (<see cref="LocalOperator" />) it is flown with the game's own control, with the thrust of a multiple of the Seamoth's speed and the leash past the range, and it sends where it is and
/// whether its lights are on a few times a second (<see cref="CyclopsDronePose" />).</item>
/// <item>On every other client the copy follows those poses and shows the pilot's lights; its body is kinematic and touches nothing. Its lights never change of their own: what switched them is put back.</item>
/// <item>Everywhere its battery is kept full and it takes no damage (the drone ends by its time, not by its battery or by a bite).</item>
/// </list>
/// </summary>
public class ScoutDrone : MonoBehaviour
{
    /// <summary>The first impacts of a drone that are written to the log (they show whether it collides at all, with what, and how fast).</summary>
    private const int IMPACTS_LOGGED = 24;

    /// <summary>How far in front of itself the drone keeps from a wall that it is stopped by (metres).</summary>
    private const float WALL_SKIN = 0.08f;

    private const int STOPS_LOGGED = 24;
    private const int PROBES_LOGGED = 12;
    private const float PROBE_SECONDS = 3f;
    private const int LIGHTS_PUT_BACK_LOGGED = 12;
    private const float HULL_IGNORE_SECONDS = 5f;
    private static readonly RaycastHit[] wallHits = new RaycastHit[24];
    private static readonly Collider[] probeColliders = new Collider[24];
    private static readonly List<Collider> droneColliders = [];
    private static int solidMask = -1;

    private MapRoomCamera droneCamera;
    private int impactsLogged;
    private bool bodyReported;
    private float nextBodyCheck;
    private int stopsLogged;
    private int probesLogged;
    private float nextProbe;
    private readonly List<Renderer> hiddenRenderers = [];
    private float nextHullIgnore;
    private int hullIgnoreLogged = -1;

    // the pose: sent by the pilot, followed by the copies
    private float nextSend;
    private bool sentOnce;
    private Vector3 lastPosition;
    private Quaternion lastRotation;
    private bool lastLightsOn;
    private float lastSentAt;
    private bool hasTarget;
    private Vector3 targetPosition;
    private Quaternion targetRotation;
    private bool wantedLights;
    private int lightsPutBack;

    /// <summary>The camera drone of the game that this is.</summary>
    public MapRoomCamera Camera
    {
        get
        {
            if (!droneCamera)
            {
                droneCamera = GetComponent<MapRoomCamera>();
            }
            return droneCamera;
        }
    }

    /// <summary>This client flies the drone: it may be controlled here (the game's <c>CanBeControlled</c> is false for a scout drone otherwise, so that no scanner room screen can fly it).</summary>
    public bool LocalOperator { get; private set; }

    /// <summary>The bay that launched the drone (the leash measures from its launch point; the pilot's drone ignores its hull).</summary>
    public DroneBay Bay { get; private set; }

    /// <summary>The Cyclops whose drone this is (the poses name it).</summary>
    public NitroxId CyclopsId { get; private set; }

    /// <summary>The scout drone of a camera, if it is one.</summary>
    public static bool Of(MapRoomCamera camera, out ScoutDrone drone)
    {
        drone = camera ? camera.GetComponent<ScoutDrone>() : null;
        return drone;
    }

    /// <summary>Set once, right after the copy is made (before it is switched on): whose drone it is, and whether this client flies it.</summary>
    public void Setup(DroneBay bay, NitroxId cyclopsId, bool localOperator)
    {
        Bay = bay;
        CyclopsId = cyclopsId;
        LocalOperator = localOperator;
        wantedLights = false;
    }

    private void Start()
    {
        MapRoomCamera camera = Camera;
        // The game's drone is a shiny thing that Stalkers carry off (its EcoTarget is type Shiny): not this one
        if (camera && camera.shinyTarget)
        {
            camera.shinyTarget.enabled = false;
        }
        // Nobody picks it up: it is nobody's item
        if (camera && camera.pickupAble)
        {
            camera.pickupAble.isPickupable = false;
        }
        // It hurts nothing it bumps into either
        if (TryGetComponent(out DealDamageOnImpact impact))
        {
            impact.enabled = false;
        }
        KeepWholeAndFull();
        if (LocalOperator)
        {
            ConfigureFlightBody();
        }
        else
        {
            HoldAsCopy();
        }
    }

    private void Update()
    {
        MapRoomCamera camera = Camera;
        if (!camera)
        {
            return;
        }
        KeepWholeAndFull();
        if (LocalOperator)
        {
            if (Bay && Time.time >= nextHullIgnore)
            {
                nextHullIgnore = Time.time + HULL_IGNORE_SECONDS;
                IgnoreOwnHull();
            }
            if (Time.time >= nextBodyCheck)
            {
                // the pilot's client moves the drone through physics: whatever made it kinematic or switched its collision off is undone (twice a second is soon enough for that)
                nextBodyCheck = Time.time + 0.5f;
                ConfigureFlightBody();
            }
            SendPose();
            return;
        }
        Follow();
        KeepLights();
    }

    /// <summary>The battery is full and the drone takes no damage, on every client (as the scanner room's cameras).</summary>
    private void KeepWholeAndFull()
    {
        MapRoomCamera camera = Camera;
        ScannerRoomCameraBattery.KeepFull(camera);
        if (camera && camera.liveMixin && !camera.liveMixin.invincible)
        {
            camera.liveMixin.invincible = true;
        }
    }

    // ---- the pose

    private void SendPose()
    {
        if (CyclopsId == null || Time.unscaledTime < nextSend)
        {
            return;
        }
        nextSend = Time.unscaledTime + ScoutDroneRules.POSE_INTERVAL_SECONDS;
        Vector3 position = transform.position;
        Quaternion rotation = transform.rotation;
        bool lightsOn = LightsOn;
        // sent when it moved or its lights changed, and now and then while it sits still: the packet may be lost, and the last one must arrive
        bool due = !sentOnce || lightsOn != lastLightsOn || Time.unscaledTime - lastSentAt >= ScoutDroneRules.POSE_RESEND_SECONDS;
        if (!due && !ScannerRoomCameraRules.PoseChanged((position - lastPosition).magnitude, Quaternion.Angle(rotation, lastRotation)))
        {
            return;
        }
        if (sentOnce && lightsOn != lastLightsOn)
        {
            Log.Info($"[VehicleUpgrades] scout drone: the pilot switched the lights {(lightsOn ? "on" : "off")}: sent to the others");
        }
        sentOnce = true;
        lastPosition = position;
        lastRotation = rotation;
        lastLightsOn = lightsOn;
        lastSentAt = Time.unscaledTime;
        NitroxServiceLocator.LocateService<IPacketSender>().Send(new CyclopsDronePose(CyclopsId, position.ToDto(), rotation.ToDto(), lightsOn));
    }

    /// <summary>A copy that another player flies: where the pilot has it now and whether its lights are on.</summary>
    public void OnPose(Vector3 position, Quaternion rotation, bool lightsOn)
    {
        if (LocalOperator)
        {
            return;
        }
        if (!hasTarget)
        {
            // the first pose is where it is now: no slide from the launch point
            transform.SetPositionAndRotation(position, rotation);
        }
        targetPosition = position;
        targetRotation = rotation;
        hasTarget = true;
        if (wantedLights != lightsOn)
        {
            Log.Info($"[VehicleUpgrades] scout drone: the pilot has the lights {(lightsOn ? "on" : "off")}: this copy shows them so");
        }
        wantedLights = lightsOn;
    }

    private void Follow()
    {
        if (!hasTarget)
        {
            return;
        }
        float blend = ScannerRoomCameraRules.FollowBlend(Time.deltaTime);
        transform.SetPositionAndRotation(Vector3.Lerp(transform.position, targetPosition, blend), Quaternion.Slerp(transform.rotation, targetRotation, blend));
    }

    /// <summary>A copy shows the pilot's lights (off until the first pose says otherwise); whatever switched them on this copy is undone (and logged, the first times).</summary>
    private void KeepLights()
    {
        MapRoomCamera camera = Camera;
        if (!camera || !camera.lightsParent || camera.lightsParent.activeSelf == wantedLights)
        {
            return;
        }
        camera.lightsParent.SetActive(wantedLights);
        if (lightsPutBack < LIGHTS_PUT_BACK_LOGGED && hasTarget)
        {
            lightsPutBack++;
            Log.Info($"[VehicleUpgrades] scout drone: the lights of this copy changed on their own: put back {(wantedLights ? "on" : "off")}, as the pilot has them");
        }
    }

    /// <summary>A copy is moved by the poses only: kinematic, and it touches nothing (it cannot push a hull or a creature on this client).</summary>
    private void HoldAsCopy()
    {
        Rigidbody body = Camera ? Camera.rigidBody : null;
        if (!body)
        {
            return;
        }
        body.isKinematic = true;
        body.detectCollisions = false;
    }

    public bool LightsOn => Camera && Camera.lightsParent && Camera.lightsParent.activeSelf;

    /// <summary>Where the drone's signal comes from: the launch point of its bay (the game measures the distance from the screen it is flown from, which sits there).</summary>
    public Vector3 HomePosition => Bay ? Bay.LaunchPosition : transform.position;

    /// <summary>
    /// The body of a drone that this client flies: a rigidbody that physics moves (not kinematic: the prefab's or a loose item's treatment may make it so), that detects collisions, with the
    /// collider on, and with continuous collision detection against moving bodies as well as static ones (<see cref="CollisionDetectionMode.ContinuousDynamic" />). The prefab has plain continuous detection, which sweeps
    /// against static colliders only; a base carries a rigidbody of its own, and a drone at twice a Seamoth's speed crosses a thin wall in a step. What it had to change is logged, once per flight.
    /// </summary>
    public void ConfigureFlightBody()
    {
        MapRoomCamera camera = Camera;
        Rigidbody body = camera ? camera.rigidBody : null;
        if (!body)
        {
            return;
        }
        List<string> changes = [];
        if (body.isKinematic)
        {
            body.isKinematic = false;
            changes.Add("it was kinematic");
        }
        if (body.collisionDetectionMode != CollisionDetectionMode.ContinuousDynamic)
        {
            changes.Add($"detection was {body.collisionDetectionMode}");
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        }
        if (!body.detectCollisions)
        {
            body.detectCollisions = true;
            changes.Add("it did not detect collisions");
        }
        int solid = 0;
        foreach (Collider collider in GetComponentsInChildren<Collider>(true))
        {
            if (collider.isTrigger)
            {
                continue;
            }
            solid++;
            if (!collider.enabled)
            {
                collider.enabled = true;
                changes.Add($"collider {collider.name} was off");
            }
        }
        if (!bodyReported || changes.Count > 0)
        {
            bodyReported = true;
            Log.Info($"[VehicleUpgrades] scout drone: flight body: {solid} solid colliders, layer {gameObject.layer}, detection {body.collisionDetectionMode}, mass {body.mass:F1}, drag {body.drag:F2}{(changes.Count > 0 ? $"; changed: {string.Join(", ", changes)}" : "; nothing to change")}");
        }
    }

    private void OnCollisionEnter(Collision collision)
    {
        if (impactsLogged >= IMPACTS_LOGGED)
        {
            return;
        }
        impactsLogged++;
        Collider other = collision.collider;
        Log.Info($"[VehicleUpgrades] scout drone: hit {(other ? other.name : "?")} (layer {(other ? other.gameObject.layer : -1)}, root {(other ? other.transform.root.name : "?")}) at {collision.relativeVelocity.magnitude:F1} m/s");
    }

    /// <summary>
    /// The game's physics step of the drone with the mod's changes (<c>MapRoomCamera.FixedUpdate</c>, whose body this is): the thrust of <see cref="ScoutDroneRules.ThrustAcceleration" /> instead of the literal 20,
    /// and past the range the leash takes the outward part out of the wish, so that the drone can only come back. Only the operator's client controls the drone.
    /// </summary>
    public void PhysicsStep()
    {
        MapRoomCamera camera = Camera;
        if (!camera || !camera.rigidBody || !camera.IsControlled())
        {
            return;
        }
        // The game flies the drone in water only
        if (camera.transform.position.y >= camera.worldForces.waterDepth)
        {
            return;
        }
        Vector3 wish = camera.transform.rotation * camera.wishDir;
        Vector3 away = camera.transform.position - HomePosition;
        float distance = away.magnitude;
        if (distance > 0.001f)
        {
            Vector3 outward = away / distance;
            (float x, float y, float z) = ScoutDroneRules.Leash(distance, VehicleUpgradeSettings.DroneRange, outward.x, outward.y, outward.z, wish.x, wish.y, wish.z);
            wish = new Vector3(x, y, z);
        }
        float thrust = ScoutDroneRules.ThrustAcceleration(VehicleUpgradeSettings.DroneSpeedFactor, camera.rigidBody.drag, Time.fixedDeltaTime);
        camera.rigidBody.AddForce(thrust * wish, ForceMode.Acceleration);
        camera.StabilizeRoll();
        KeepOutOfWalls(camera.rigidBody);
        ProbeSurroundings(camera.rigidBody);
    }

    /// <summary>What the drone cannot fly into: the terrain, the bases and their clip proxies, the hulls and the vehicles (not the player, the triggers, loose items or creatures).</summary>
    private static int SolidMask
    {
        get
        {
            if (solidMask < 0)
            {
                solidMask = LayerMask.GetMask("Default", "BuiltEntities", "Vehicle", "TerrainCollider", "SubRigidbodyExclude", "BaseClipProxy");
            }
            return solidMask;
        }
    }

    private float BodyRadius
    {
        get
        {
            SphereCollider sphere = GetComponent<SphereCollider>();
            return sphere ? sphere.radius * Mathf.Max(transform.lossyScale.x, Mathf.Max(transform.lossyScale.y, transform.lossyScale.z)) : 0.35f;
        }
    }

    /// <summary>
    /// The wall that stops the drone, by a query and not by the physics engine's contacts: before every step a sphere the size of the drone is swept along its velocity, and when a solid thing lies within the step
    /// the part of the velocity that goes into it is taken out (the rest slides along it), so that the drone ends the step at <see cref="WALL_SKIN" /> from it. Whatever the contacts of the rigidbody do or do not
    /// do (a build without continuous detection saw no impact at all in two minutes of flight), a drone at twice a Seamoth's speed cannot cross a wall or the sea floor.
    /// </summary>
    private void KeepOutOfWalls(Rigidbody body)
    {
        Vector3 velocity = body.velocity;
        float speed = velocity.magnitude;
        if (speed < 0.3f)
        {
            return;
        }
        float step = Time.fixedDeltaTime;
        Vector3 direction = velocity / speed;
        int count = Physics.SphereCastNonAlloc(body.position, BodyRadius * 0.95f, direction, wallHits, speed * step + WALL_SKIN, SolidMask, QueryTriggerInteraction.Ignore);
        int nearest = -1;
        float nearestDistance = float.MaxValue;
        for (int i = 0; i < count; i++)
        {
            RaycastHit hit = wallHits[i];
            Collider other = hit.collider;
            if (!other || other.attachedRigidbody == body || other.transform.IsChildOf(transform) || hit.distance >= nearestDistance || other.GetComponentInParent<Creature>())
            {
                continue;
            }
            nearest = i;
            nearestDistance = hit.distance;
        }
        if (nearest < 0)
        {
            return;
        }
        RaycastHit wall = wallHits[nearest];
        float into = Vector3.Dot(velocity, wall.normal);
        if (into >= 0f)
        {
            return;
        }
        Vector3 slide = velocity - wall.normal * into;
        float room = Mathf.Max(0f, wall.distance - WALL_SKIN);
        body.velocity = slide + direction * (room / step);
        if (stopsLogged < STOPS_LOGGED)
        {
            stopsLogged++;
            Collider hitCollider = wall.collider;
            Log.Info($"[VehicleUpgrades] scout drone: stopped by {hitCollider.name} (layer {hitCollider.gameObject.layer}, root {hitCollider.transform.root.name}) {wall.distance:F2} m ahead at {speed:F1} m/s");
        }
    }

    /// <summary>
    /// A line in the log every few seconds of the first flights: how many solid colliders there are within a few metres of the drone and what is under it, so that a drone that flies through something can be told from
    /// terrain whose colliders are not loaded where the drone is.
    /// </summary>
    private void ProbeSurroundings(Rigidbody body)
    {
        if (probesLogged >= PROBES_LOGGED || Time.time < nextProbe)
        {
            return;
        }
        nextProbe = Time.time + PROBE_SECONDS;
        probesLogged++;
        Vector3 here = body.position;
        int near = Physics.OverlapSphereNonAlloc(here, 6f, probeColliders, SolidMask, QueryTriggerInteraction.Ignore);
        string nearest = near > 0 && probeColliders[0] ? $"{probeColliders[0].name} on layer {probeColliders[0].gameObject.layer}, root {probeColliders[0].transform.root.name}" : "none";
        string ground = Physics.Raycast(here, Vector3.down, out RaycastHit below, 80f, SolidMask, QueryTriggerInteraction.Ignore) ? $"{below.distance:F1} m below ({below.collider.name}, layer {below.collider.gameObject.layer})" : "none within 80 m";
        Log.Info($"[VehicleUpgrades] scout drone: probe at {here.ToString("F0")}: {near} solid colliders within 6 m (first: {nearest}); ground {ground}; speed {body.velocity.magnitude:F1} m/s");
    }

    /// <summary>
    /// The drone's own picture is not shown to the one who flies it: the game's camera sits at the drone and the model is behind it, which is as good as hidden, but a camera that is a little off (or ahead of the
    /// drone for a frame at twice the Seamoth's speed) shows the rear and the fins. The meshes are switched off on the operator's client only; the others see the drone.
    /// </summary>
    public void HideOwnModel()
    {
        MapRoomCamera camera = Camera;
        Transform effect = camera && camera.screenEffectModel ? camera.screenEffectModel.transform : null;
        hiddenRenderers.Clear();
        foreach (Renderer renderer in GetComponentsInChildren<Renderer>(true))
        {
            bool mesh = renderer is MeshRenderer || renderer is SkinnedMeshRenderer;
            if (!mesh || !renderer.enabled || (effect && (renderer.transform == effect || renderer.transform.IsChildOf(effect))))
            {
                continue;
            }
            renderer.enabled = false;
            hiddenRenderers.Add(renderer);
        }
        Log.Info($"[VehicleUpgrades] scout drone: its own model is hidden from its operator ({hiddenRenderers.Count} meshes)");
    }

    public void ShowOwnModel()
    {
        foreach (Renderer renderer in hiddenRenderers)
        {
            if (renderer)
            {
                renderer.enabled = true;
            }
        }
        hiddenRenderers.Clear();
    }

    /// <summary>
    /// The drone never touches its own Cyclops through physics: a drone that overlapped the hull's port wing (left_wing) in the old dock was pushed out of the overlap every physics step, which pushed the Cyclops
    /// sideways with nobody at the helm (play-test of 2026-12-13: "scout drone: hit left_wing at 0.0 m/s" and the hull moving by itself). Every pair of a collider of the pilot's drone and a solid collider of its
    /// Cyclops is ignored (again every few seconds: the game forgets an ignored pair when a collider is switched off and on, and the hull gains colliders). The pilot still cannot fly through the hull: the drone is
    /// stopped by a sweep (<see cref="KeepOutOfWalls" />), which a pair that physics ignores does not change. The copies on the other clients detect no collisions at all.
    /// </summary>
    private void IgnoreOwnHull()
    {
        SubRoot hull = Bay ? Bay.SubRoot : null;
        if (!hull)
        {
            return;
        }
        droneColliders.Clear();
        foreach (Collider own in GetComponentsInChildren<Collider>(true))
        {
            if (own && !own.isTrigger)
            {
                droneColliders.Add(own);
            }
        }
        if (droneColliders.Count == 0)
        {
            return;
        }
        int pairs = 0;
        int hullColliders = 0;
        foreach (Collider other in hull.GetComponentsInChildren<Collider>(true))
        {
            if (!other || other.isTrigger || other.transform.IsChildOf(transform))
            {
                continue;
            }
            hullColliders++;
            foreach (Collider own in droneColliders)
            {
                Physics.IgnoreCollision(own, other, true);
                pairs++;
            }
        }
        if (hullColliders != hullIgnoreLogged)
        {
            hullIgnoreLogged = hullColliders;
            Log.Info($"[VehicleUpgrades] scout drone: its {droneColliders.Count} colliders ignore the {hullColliders} solid colliders of its own Cyclops {hull.name} ({pairs} pairs): it cannot push the hull");
        }
        droneColliders.Clear();
    }

    private void OnDestroy()
    {
        ShowOwnModel();
    }
}

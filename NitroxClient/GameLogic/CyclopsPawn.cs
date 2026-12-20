using System;
using System.Collections.Generic;
using NitroxClient.GameLogic.PlayerLogic.PlayerModel.Abstract;
using NitroxClient.MonoBehaviours.Cyclops;
using UnityEngine;

namespace NitroxClient.GameLogic;

/// <summary>
/// A virtual entity responsible for one player's movement in the cyclops.
/// It simulates the local player's movements by creating a fake player in a <see cref="VirtualCyclops"/>'s instance and then giving data about the real movement.
/// </summary>
public class CyclopsPawn
{
    private static readonly List<CharacterController> controllers = [];
    public static readonly int PLAYER_LAYER = 1 << LayerMask.NameToLayer("Player");

    private readonly INitroxPlayer player;
    private readonly NitroxCyclops cyclops;
    private readonly Transform virtualTransform;
    private readonly Transform realCyclopsTransform;
    private readonly bool isLocalPlayer;
    public readonly GameObject RealObject;
    public GameObject Handle;
    public CharacterController Controller;
    public Func<bool> MaintainPredicate;

    public Vector3 Position
    {
        get => Handle.transform.position;
        set { Handle.transform.position = value; }
    }

    public CyclopsPawn(INitroxPlayer player, NitroxCyclops cyclops)
    {
        this.player = player;
        this.cyclops = cyclops;
        virtualTransform = VirtualCyclops.Instance.transform;
        realCyclopsTransform = cyclops.transform;

        if (player is ILocalNitroxPlayer)
        {
            isLocalPlayer = true;
            RealObject = Player.mainObject;
            CyclopsMotor cyclopsMotor = Player.mainObject.GetComponent<CyclopsMotor>();
            MaintainPredicate = () => cyclopsMotor.canControl && !Player.main.isPiloting;
        }
        else if (player is RemotePlayer remotePlayer)
        {
            RealObject = remotePlayer.Body;
            // A sleeper's body is a child of his bed (RemotePlayer.EnterBed): the pawn's place in the Cyclops, written as the body's local position, would throw it out of the bed
            MaintainPredicate = () => !remotePlayer.PilotingChair && !remotePlayer.BedRoot;
        }

        Initialize($"{player.PlayerName}-Pawn", RealObject.transform.localPosition);
    }

    public void Initialize(string name, Vector3 localPosition)
    {
        PlayerController playerController = Player.main.GetComponent<PlayerController>();
        GroundMotor groundMotor = Player.main.GetComponent<GroundMotor>();
        CharacterController reference = Player.main.GetComponent<CharacterController>();

        Handle = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        Handle.layer = 1 << PLAYER_LAYER;
        Handle.name = name;
        Handle.transform.parent = virtualTransform;
        Handle.transform.localPosition = localPosition;
        GameObject.DestroyImmediate(Handle.GetComponent<Collider>());

        Controller = Handle.AddComponent<CharacterController>();
        Controller.height = playerController.standheight - playerController.cameraOffset;
        // Calculation from Groundmotor.SetControllerHeight
        Vector3 center = groundMotor.colliderCenter;
        center.y = -Controller.height * 0.5f - playerController.cameraOffset;
        Controller.center = center;
        Controller.radius = playerController.controllerRadius;
        Controller.skinWidth = reference.skinWidth;
        Controller.stepOffset = groundMotor.controller.stepOffset;
        Controller.slopeLimit = groundMotor.controller.slopeLimit;

        RegisterController();

        Handle.AddComponent<CyclopsPawnIdentifier>().Pawn = this;
    }

    public void RegisterController()
    {
        foreach (CharacterController controller in controllers)
        {
            Physics.IgnoreCollision(controller, Controller);
        }
        controllers.Add(Controller);
    }

    public void SetReference()
    {
        Handle.transform.localPosition = RealObject.transform.localPosition;
        if (!isLocalPlayer)
        {
            Handle.transform.localRotation = RealObject.transform.localRotation;
        }
    }

    /// <summary>
    ///     Seconds after the local player gets out of a vehicle in the Cyclops during which the pawn follows the body (<see cref="FollowBody" />): getting out of a vehicle docked in the Cyclops
    ///     puts the player below the bay and climbs them up into it, about 3 s.
    /// </summary>
    public const float VEHICLE_EXIT_FOLLOW_TIME = 5f;

    /// <summary>Until this <c>Time.time</c> the local pawn goes where the game puts the body instead of putting the body back on the pawn.</summary>
    private float followBodyUntil = float.NegativeInfinity;
    private string followReason = "";
    private int followFrames;
    private float followDistance;

    /// <summary>
    ///     The game moves the local body itself for a while (getting out of a vehicle docked in the Cyclops and climbing up into the bay): the pawn follows the body for <paramref name="seconds" />,
    ///     otherwise <see cref="MaintainPosition" /> pulls the body back every frame and the player is stuck where they sat in the vehicle. Only this case: elsewhere (ladders, the hatch) the pawn leads as before.
    /// </summary>
    public void FollowBody(float seconds, string reason)
    {
        if (!isLocalPlayer)
        {
            return;
        }
        followBodyUntil = Time.time + seconds;
        followReason = reason;
        followFrames = 0;
        followDistance = 0f;
        SetReference();
    }

    public void MaintainPosition()
    {
        if (isLocalPlayer && !float.IsNegativeInfinity(followBodyUntil))
        {
            if (Time.time < followBodyUntil && RealObject.transform.parent == realCyclopsTransform)
            {
                followDistance += Vector3.Distance(RealObject.transform.localPosition, Handle.transform.localPosition);
                followFrames++;
                SetReference();
                return;
            }
            Log.Info($"[PassengerHeight] {player.PlayerName} (own body): the pawn followed the body for {VEHICLE_EXIT_FOLLOW_TIME:F0} s after {followReason} ({followFrames} frames, {followDistance:F2} m in all), it leads again from hull-local {Handle.transform.localPosition.ToString("F2")}");
            followBodyUntil = float.NegativeInfinity;
        }

        RealObject.transform.localPosition = Handle.transform.localPosition;
        RealObject.transform.rotation = realCyclopsTransform.rotation;
        if (!isLocalPlayer)
        {
            RealObject.transform.localRotation = Handle.transform.localRotation;
        }
    }

    public void Unregister()
    {
        if (cyclops)
        {
            if (isLocalPlayer)
            {
                cyclops.OnLocalPlayerExit();
            }
            else
            {
                cyclops.OnPlayerExit((RemotePlayer)player);
            }
        }
    }

    /// <summary>
    /// Replicates openable being blocked only if the pawn causing the block is in the cyclops associated to the virtual one.
    /// </summary>
    public void BlockOpenable(Openable openable, bool blockState)
    {
        if (cyclops.Virtual)
        {
            openable.blocked = blockState;
            cyclops.Virtual.ReplicateBlock(openable, blockState);
        }
    }

    public void Terminate()
    {
        controllers.Remove(Controller);
        GameObject.Destroy(Handle);
    }
}

public class CyclopsPawnIdentifier : MonoBehaviour
{
    public CyclopsPawn Pawn;
}

using System.Runtime.CompilerServices;
using UnityEngine;

namespace NitroxClient.MonoBehaviours.Cyclops;

/// <summary>
/// Puts a player's dot on the threat indicator of a Cyclops (the game's <c>CyclopsSonarDisplay</c>, the hologram to the right of the helm) inside its small Cyclops model (<c>CyclopsMini</c>), where the player stands
/// in the real hull. The game draws every dot at the sonar's scale (<c>hull position * radarDisplaySize / radarScanSize</c>, 0.00962 display units per metre), which is right for creatures around the Cyclops
/// but not for players inside it: the model is drawn smaller than that (0.436 units long for the 54 m hull, 0.00807 units per metre) and further forward, so the players' dots ran off its stern and never
/// reached its bow (measured in the play-test of 15 December 2026). This moves the dot, after the game placed it, to the same place in the model. Its height is left as the game draws it.
/// </summary>
public sealed class PlayerSonarDotAligner : MonoBehaviour
{
    private const string MODEL_NAME = "CyclopsMini";

    /// <summary>The hull's length and the middle of that length along its forward axis (metres, in the frame of the Cyclops), from its colliders.</summary>
    private const float HULL_LENGTH = 54.0f;
    private const float HULL_CENTER_Z = 0.8f;

    /// <summary>The model when it cannot be measured (display units, in the frame of the display), from the same play-test.</summary>
    private const float FALLBACK_MODEL_LENGTH = 0.4357f;
    private const float FALLBACK_MODEL_CENTER_X = 0f;
    private const float FALLBACK_MODEL_CENTER_Z = 0.044f;

    private sealed class ModelFrame
    {
        public float CenterX;
        public float CenterZ;
        public float UnitsPerMetre;
    }

    private static readonly ConditionalWeakTable<CyclopsSonarDisplay, ModelFrame> modelFrames = new();

    private GameObject body;
    private CyclopsSonarDisplay display;
    private Transform hull;
    private ModelFrame frame;

    public static void Attach(CyclopsHUDSonarPing ping, GameObject playerBody)
    {
        CyclopsSonarDisplay display = ping.GetComponentInParent<CyclopsSonarDisplay>();
        SubRoot cyclops = ping.GetComponentInParent<SubRoot>();
        if (!display || !cyclops || !playerBody)
        {
            return;
        }
        PlayerSonarDotAligner aligner = ping.gameObject.EnsureComponent<PlayerSonarDotAligner>();
        aligner.body = playerBody;
        aligner.display = display;
        aligner.hull = cyclops.transform;
        aligner.frame = modelFrames.GetValue(display, Measure);
    }

    private void LateUpdate()
    {
        if (!body || !display || !hull || frame == null)
        {
            return;
        }
        Vector3 inHull = hull.InverseTransformPoint(body.transform.position);
        Vector3 drawn = display.transform.InverseTransformPoint(transform.position);
        Vector3 inModel = new(frame.CenterX + inHull.x * frame.UnitsPerMetre, drawn.y, frame.CenterZ + (inHull.z - HULL_CENTER_Z) * frame.UnitsPerMetre);
        transform.position = display.transform.TransformPoint(inModel);
    }

    /// <summary>The middle and the scale of the small model in the frame of the display, from its mesh (the model turns with the display, so its own bounds are exact), or the play-test's numbers.</summary>
    private static ModelFrame Measure(CyclopsSonarDisplay display)
    {
        MeshFilter model = FindModel(display.transform);
        if (model && model.sharedMesh)
        {
            Bounds mesh = model.sharedMesh.bounds;
            Bounds local = new(display.transform.InverseTransformPoint(model.transform.TransformPoint(mesh.min)), Vector3.zero);
            for (int i = 1; i < 8; i++)
            {
                Vector3 corner = new((i & 1) == 0 ? mesh.min.x : mesh.max.x, (i & 2) == 0 ? mesh.min.y : mesh.max.y, (i & 4) == 0 ? mesh.min.z : mesh.max.z);
                local.Encapsulate(display.transform.InverseTransformPoint(model.transform.TransformPoint(corner)));
            }
            if (local.size.z > 0.01f)
            {
                ModelFrame measured = new() { CenterX = local.center.x, CenterZ = local.center.z, UnitsPerMetre = local.size.z / HULL_LENGTH };
                Log.Info($"[ThreatIndicator] player dots follow the small Cyclops model: middle ({measured.CenterX:F4}, {measured.CenterZ:F4}), {measured.UnitsPerMetre:F5} display units per metre");
                return measured;
            }
        }
        Log.Warn($"[ThreatIndicator] the small Cyclops model ({MODEL_NAME}) of the threat indicator could not be measured; player dots use the numbers of the play-test");
        return new ModelFrame { CenterX = FALLBACK_MODEL_CENTER_X, CenterZ = FALLBACK_MODEL_CENTER_Z, UnitsPerMetre = FALLBACK_MODEL_LENGTH / HULL_LENGTH };
    }

    private static MeshFilter FindModel(Transform root)
    {
        foreach (MeshFilter filter in root.GetComponentsInChildren<MeshFilter>(true))
        {
            if (filter.name == MODEL_NAME)
            {
                return filter;
            }
        }
        return null;
    }
}

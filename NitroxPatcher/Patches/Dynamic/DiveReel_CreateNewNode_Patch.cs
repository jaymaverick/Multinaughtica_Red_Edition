using System.Reflection;
using Nitrox.Model.DataStructures;
using NitroxClient.GameLogic;
using UnityEngine;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
/// The local player threw a disc with the Pathfinder Tool: the server and the other players are told, so that everybody sees it (docs/coop/PATHFINDER.md). The discs that the game makes again while it loads a
/// tool (<c>loadingNode</c>) are not throws.
/// </summary>
public sealed partial class DiveReel_CreateNewNode_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((DiveReel t) => t.CreateNewNode(default, default, default));

    public static void Postfix(DiveReel __instance, Vector3 createPos, bool isFirst, bool loadingNode)
    {
        if (loadingNode || !Player.main || __instance.usingPlayer != Player.main || __instance.nodes.Count == 0)
        {
            return;
        }
        // The tool keeps its discs as DiveReelNode components
        DiveReelNode lastNode = __instance.nodes[__instance.nodes.Count - 1];
        if (!lastNode || !__instance.TryGetIdOrWarn(out NitroxId reelId))
        {
            return;
        }
        GameObject node = lastNode.gameObject;
        PathfinderDiscs.OnLocalThrow(__instance, reelId, node, createPos, isFirst, MainCamera.camera.transform.forward);
    }
}

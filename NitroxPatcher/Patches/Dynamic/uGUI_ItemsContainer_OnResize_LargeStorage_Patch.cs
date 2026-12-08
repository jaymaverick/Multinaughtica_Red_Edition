using System.Reflection;
using NitroxClient.MonoBehaviours.Gui.InGame;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
/// The large storage (docs/coop/LARGE_STORAGE.md): after the PDA's inventory page has sized a grid for its container, a grid higher than eight rows is put into a scrolling window
/// (<see cref="LargeStorageScroll" />). The arguments are read by position, so a renamed parameter in the game does not break the patch.
/// </summary>
public sealed partial class uGUI_ItemsContainer_OnResize_LargeStorage_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((uGUI_ItemsContainer t) => t.OnResize(default, default));

    public static void Postfix(uGUI_ItemsContainer __instance, object[] __args)
    {
        if (__args is { Length: >= 2 } && __args[0] is int width && __args[1] is int height)
        {
            LargeStorageScroll.OnGridResized(__instance, width, height);
        }
    }
}

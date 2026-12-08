using System.Reflection;
using NitroxClient.GameLogic;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
/// The large storage (docs/coop/LARGE_STORAGE.md): a Seamoth storage module keeps its container on the module itself (<see cref="SeamothStorageContainer" />), made from its <c>width</c> and <c>height</c>
/// when the module wakes up. A storage module gets the large size; the torpedo modules, which use the same component, keep theirs.
/// </summary>
public sealed partial class SeamothStorageContainer_Awake_LargeStorage_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((SeamothStorageContainer t) => t.Awake());

    public static void Prefix(SeamothStorageContainer __instance)
    {
        if (!LargeStorage.IsLarge(__instance))
        {
            return;
        }
        __instance.width = LargeStorage.Width;
        __instance.height = LargeStorage.Height;
        // Made already (it should not be at this point, but the module may have been set up from a save first)
        __instance.container?.Resize(LargeStorage.Width, LargeStorage.Height);
    }
}

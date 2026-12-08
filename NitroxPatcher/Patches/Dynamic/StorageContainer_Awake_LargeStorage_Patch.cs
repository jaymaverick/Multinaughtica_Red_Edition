using System.Reflection;
using NitroxClient.GameLogic;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
/// The large storage (docs/coop/LARGE_STORAGE.md): <c>StorageContainer.Awake</c> makes the container with the <c>width</c> and <c>height</c> of the prefab, so the lockers, the Carry-All, the Waterproof Locker,
/// the escape pod locker, the Cyclops lockers and the Prawn Suit's storage (<see cref="LargeStorage.IsLarge(StorageContainer)" />) get the large size before that. Every client does the same, so a container
/// that another player fills arrives into a grid of the same size; the server only compares against the sizes that the clients report.
/// </summary>
public sealed partial class StorageContainer_Awake_LargeStorage_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((StorageContainer t) => t.Awake());

    public static void Prefix(StorageContainer __instance)
    {
        // Only the fields: the container itself is made by Awake from them, right after this
        if (LargeStorage.IsLarge(__instance))
        {
            __instance.width = LargeStorage.Width;
            __instance.height = LargeStorage.Height;
        }
    }
}

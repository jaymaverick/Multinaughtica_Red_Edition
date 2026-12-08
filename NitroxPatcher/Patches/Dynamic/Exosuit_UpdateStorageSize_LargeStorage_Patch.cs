using System.Reflection;
using NitroxClient.GameLogic;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
/// The large storage (docs/coop/LARGE_STORAGE.md): the Prawn Suit sizes its storage again whenever its modules change (four rows and one more per storage module). With the large storage the
/// Prawn Suit always has the large size, so the game's size is replaced right after it was set.
/// </summary>
public sealed partial class Exosuit_UpdateStorageSize_LargeStorage_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((Exosuit t) => t.UpdateStorageSize());

    public static void Postfix(Exosuit __instance)
    {
        if (__instance.storageContainer)
        {
            __instance.storageContainer.Resize(LargeStorage.Width, LargeStorage.Height);
        }
    }
}

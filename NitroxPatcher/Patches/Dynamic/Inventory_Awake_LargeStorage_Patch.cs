using System.Reflection;
using NitroxClient.GameLogic;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
/// The large storage (docs/coop/LARGE_STORAGE.md): <c>Inventory.Awake</c> makes the player's inventory six wide and eight high; it is made the large size right after. The other players' copies of this
/// inventory (<see cref="RemotePlayer.Inventory" />) are made with the same size.
/// </summary>
public sealed partial class Inventory_Awake_LargeStorage_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((Inventory t) => t.Awake());

    public static void Postfix(Inventory __instance)
    {
        __instance.container?.Resize(LargeStorage.Width, LargeStorage.Height);
    }
}

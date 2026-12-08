using System;
using System.Collections.Generic;
using System.IO;
using Nitrox.Model.Helper;
using Nitrox.Model.Subnautica.DataStructures.GameLogic;
using UnityEngine;

namespace NitroxClient.GameLogic;

/// <summary>
/// The large storage (docs/coop/LARGE_STORAGE.md): which containers of the game get the bigger grid, and how big it is. On a server the size is the one the server sent with the reservation
/// (<see cref="UseServerSize" />), so every player has the same grids. In single player it comes from <c>%APPDATA%\Nitrox\storage.cfg</c>, read once when the game first asks (the file is
/// written with the defaults, 7 by 30, if it does not exist). The scroll of the PDA is <see cref="MonoBehaviours.Gui.InGame.LargeStorageScroll" />.
/// </summary>
public static class LargeStorage
{
    private static bool loaded;
    private static int width = StorageSizeRules.DEFAULT_WIDTH;
    private static int height = StorageSizeRules.DEFAULT_HEIGHT;

    /// <summary>The size the server sent with the reservation, while this game is on a server; null in single player.</summary>
    private static (int Width, int Height)? serverSize;

    public static int Width
    {
        get
        {
            if (serverSize is { } size)
            {
                return size.Width;
            }
            EnsureLoaded();
            return width;
        }
    }

    public static int Height
    {
        get
        {
            if (serverSize is { } size)
            {
                return size.Height;
            }
            EnsureLoaded();
            return height;
        }
    }

    /// <summary>
    /// Uses the server's size instead of <c>storage.cfg</c> from now until <see cref="UseLocalSize" />. Called when the server granted the reservation, in the main menu, before the game makes
    /// the player's inventory and the first lockers. The file is not touched.
    /// </summary>
    public static void UseServerSize(int serverWidth, int serverHeight)
    {
        List<string> messages = [];
        (int Width, int Height) size = StorageSizeRules.Clamp(serverWidth, serverHeight, messages);
        foreach (string message in messages)
        {
            Log.Warn($"[LargeStorage] The server sent {message}");
        }
        serverSize = size;
        Log.Info($"[LargeStorage] Storage size {size.Width}x{size.Height} from the server (storage.cfg is not used on a server)");
    }

    /// <summary>Back to <c>storage.cfg</c> (single player) when the game leaves the server.</summary>
    public static void UseLocalSize()
    {
        if (serverSize == null)
        {
            return;
        }
        serverSize = null;
        Log.Info("[LargeStorage] Left the server, the storage size comes from storage.cfg again");
    }

    private static void EnsureLoaded()
    {
        if (loaded)
        {
            return;
        }
        loaded = true;
        string path = null;
        try
        {
            path = Path.Combine(NitroxDirectory.ConfigPath, StorageSizeRules.FILE_NAME);
            if (!File.Exists(path))
            {
                File.WriteAllText(path, StorageSizeRules.DEFAULT_FILE_TEXT);
            }
            List<string> messages = [];
            (width, height) = StorageSizeRules.Parse(File.ReadAllText(path), messages);
            foreach (string message in messages)
            {
                Log.Warn($"[LargeStorage] {path}: {message}");
            }
        }
        catch (Exception ex)
        {
            (width, height) = (StorageSizeRules.DEFAULT_WIDTH, StorageSizeRules.DEFAULT_HEIGHT);
            Log.Warn($"[LargeStorage] Could not read {path ?? StorageSizeRules.FILE_NAME}, using {width}x{height}: {ex.Message}");
        }
        Log.Info($"[LargeStorage] Storage size {width}x{height}");
    }

    /// <summary>
    /// The containers that get the large grid: the Locker, the Small Locker, the Waterproof Locker, the Carry-All, the lockers built into the Cyclops, the escape pod's locker and the Prawn Suit's storage.
    /// Everything else that is a <see cref="StorageContainer" /> (bioreactor, filtration machine, aquarium, planters, trash can, fridge, ...) keeps the game's size. Called from <c>StorageContainer.Awake</c>,
    /// where the prefab's hierarchy is already in place.
    /// </summary>
    public static bool IsLarge(StorageContainer storage)
    {
        if (!storage)
        {
            return false;
        }

        Exosuit exosuit = storage.GetComponentInParent<Exosuit>();
        if (exosuit && exosuit.storageContainer == storage)
        {
            return true;
        }

        // The nearest tech tag is the thing the container belongs to: a locker or a bag is its own object, the built-in lockers belong to the Cyclops
        TechTag techTag = storage.GetComponentInParent<TechTag>();
        TechType techType = techTag ? techTag.type : TechType.None;
        switch (techType)
        {
            case TechType.Locker:
            case TechType.SmallLocker:
            case TechType.SmallStorage: // Waterproof Locker
            case TechType.LuggageBag: // Carry-All
                return true;
        }

        // The lockers built into the Cyclops (submarine_locker_01_0N / LockerNStorageRoot); a container that sits in something else of the Cyclops is not one of them
        SubRoot subRoot = storage.GetComponentInParent<SubRoot>();
        if (subRoot && subRoot.isCyclops && (techType == TechType.Cyclops || !techTag || techTag.transform == subRoot.transform || !techTag.transform.IsChildOf(subRoot.transform)) &&
            HasNameOnPathTo(storage.transform, subRoot.transform, "locker"))
        {
            return true;
        }

        // The escape pod's locker: the pod itself has no tech type of its own that is a container
        EscapePod escapePod = storage.GetComponentInParent<EscapePod>();
        if (escapePod && (!techTag || techTag.transform == escapePod.transform || !techTag.transform.IsChildOf(escapePod.transform)))
        {
            return true;
        }

        return false;
    }

    /// <summary>A Seamoth storage module: the other modules with a container (the torpedo modules) keep their size.</summary>
    public static bool IsLarge(SeamothStorageContainer storage) => storage && CraftData.GetTechType(storage.gameObject) == TechType.VehicleStorageModule;

    private static bool HasNameOnPathTo(Transform from, Transform root, string part)
    {
        for (Transform current = from; current && current != root; current = current.parent)
        {
            if (current.name.IndexOf(part, StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return true;
            }
        }
        return false;
    }
}

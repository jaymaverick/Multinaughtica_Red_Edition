using System;
using System.Collections.Generic;
using NitroxClient.MonoBehaviours;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Subnautica.DataStructures.GameLogic;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities;
using UnityEngine;

namespace NitroxClient.GameLogic.Helper;

public static class VehicleChildEntityHelper
{
    private static readonly HashSet<Type> interactiveChildTypes = new HashSet<Type> // we must sync ids of these types when creating vehicles (mainly cyclops)
    {
        typeof(Openable),
        typeof(CyclopsLocker),
        typeof(Fabricator),
        typeof(FireExtinguisherHolder),
        typeof(StorageContainer),
        typeof(SeamothStorageContainer),
        typeof(VehicleDockingBay),
        typeof(DockedVehicleHandTarget),
        typeof(UpgradeConsole),
        typeof(DockingBayDoor),
        typeof(CyclopsDecoyLoadingTube),
        typeof(BatterySource),
        typeof(SubNameInput),
        typeof(WeldablePoint),
        typeof(CyclopsVehicleStorageTerminalManager),
        typeof(CyclopsLightingPanel)
    };

    // The seamoth and exosuit both have an EnergyMixin at the top level, the exosuit has a second one under BatterySlot2
    private static readonly HashSet<string> batteryRelativePaths = new HashSet<string>
    {
        "",
        "BatterySlot2"
    };

    public static void PopulateChildren(NitroxId vehicleId, string vehiclePath, List<Entity> toPopulate, GameObject current)
    {
        string currentPath = current.GetFullHierarchyPath();
        string relativePathName = currentPath.Replace(vehiclePath, string.Empty).TrimStart('/');

        if (relativePathName.Length > 0)
        {
            // generate one PathBasedChildEntity for a game object under the main vehicle that has an applicable mono. One per game object, not per mono: a part with two of them
            // (8 parts of a Cyclops) was listed twice under the same id, and the server and the save kept both copies (1.9.0.8)
            bool hasInteractiveMono = false;
            BatterySource batterySource = null;
            foreach (MonoBehaviour mono in current.GetComponents<MonoBehaviour>())
            {
                // We don't to accidentally tag this game object unless we know it has an applicable mono
                if (mono && interactiveChildTypes.Contains(mono.GetType()))
                {
                    hasInteractiveMono = true;
                    if (mono is BatterySource source && !batterySource)
                    {
                        batterySource = source;
                    }
                }
            }

            if (hasInteractiveMono)
            {
                NitroxId id = NitroxEntity.GetIdOrGenerateNew(current);

                PathBasedChildEntity pathBasedChildEntity = new(relativePathName, id, null, null, vehicleId, new());
                toPopulate.Add(pathBasedChildEntity);

                if (batterySource) // cyclops has a battery source as a deeply-nested child
                {
                    BatteryChildEntityHelper.PopulateInstalledBattery(batterySource, pathBasedChildEntity.ChildEntities, id);
                }
            }
        }

        if (batteryRelativePaths.Contains(relativePathName))
        {
            BatteryChildEntityHelper.TryPopulateInstalledBattery(current, toPopulate, vehicleId);
        }

        foreach (Transform child in current.transform)
        {
            PopulateChildren(vehicleId, vehiclePath, toPopulate, child.gameObject);
        }
    }
}

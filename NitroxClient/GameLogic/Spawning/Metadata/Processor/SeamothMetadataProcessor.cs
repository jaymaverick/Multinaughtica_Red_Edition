using NitroxClient.Communication;
using NitroxClient.GameLogic.FMOD;
using NitroxClient.GameLogic.Spawning.Metadata.Processor.Abstract;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;
using Nitrox.Model.Subnautica.Packets;
using UnityEngine;

namespace NitroxClient.GameLogic.Spawning.Metadata.Processor;

public class SeamothMetadataProcessor : VehicleMetadataProcessor<SeamothMetadata>
{
    public SeamothMetadataProcessor(LiveMixinManager liveMixinManager) : base(liveMixinManager)
    { }

    public override void ProcessMetadata(GameObject gameObject, SeamothMetadata metadata)
    {
        if (!gameObject.TryGetComponent(out SeaMoth seamoth))
        {
            Log.ErrorOnce($"[{nameof(SeamothMetadataProcessor)}] Could not find {nameof(SeaMoth)} on {gameObject}");
            return;
        }

        if (!gameObject.TryGetComponent(out SubName subName))
        {
            Log.ErrorOnce($"[{nameof(SeamothMetadataProcessor)}] Could not find {nameof(SubName)} on {gameObject}");
            return;
        }

        using (PacketSuppressor<EntityMetadataUpdate>.Suppress())
        {
            SetLights(seamoth, metadata.LightsOn);
            SetHealth(seamoth.gameObject, metadata.Health);
            SetInPrecursor(seamoth, metadata.InPrecursor);
            SetNameAndColors(subName, metadata.Name, metadata.Colors);
        }
    }

    private void SetLights(SeaMoth seamoth, bool lightsOn)
    {
        ToggleLights toggleLights = seamoth.toggleLights;
        bool wasOn = toggleLights.GetLightsActive();

        // What the server has: a copy that changes its lights on its own is put back to it (SeaMoth_onLightsToggled_Patch)
        if (seamoth.TryGetNitroxId(out NitroxId id) && VehicleLightsState.Remember(id, lightsOn))
        {
            Log.Info($"[VehicleLights] Seamoth {id}: the server has the lights {(lightsOn ? "on" : "off")}, this client had them {(wasOn ? "on" : "off")}{(toggleLights.lightsParent ? $" (lamps shown: {toggleLights.lightsParent.activeSelf})" : "")}");
        }

        if (lightsOn == wasOn)
        {
            // Lights are already in the desired state, nothing to do.
            return;
        }

        using (FMODSystem.SuppressSendingSounds())
        {
            seamoth.toggleLights.SetLightsActive(lightsOn);
        }
    }
}

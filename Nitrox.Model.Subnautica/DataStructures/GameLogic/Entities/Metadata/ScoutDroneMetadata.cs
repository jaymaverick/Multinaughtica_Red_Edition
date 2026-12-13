using System;
using System.Runtime.Serialization;
using BinaryPack.Attributes;
using Nitrox.Model.DataStructures;

namespace Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;

/// <summary>
///     What the world keeps of a Scout Drone (docs/coop/VEHICLE_UPGRADES.md, station 4): the bay it belongs to and whether it sits in the dock, its health, its battery and its lights. The bay (<see cref="CyclopsId" /> and
///     <see cref="Docked" />) is the server's: it writes them whenever the bay changes and keeps them when a client reports (a client report is only its <see cref="Health" />), so a world that is saved with a drone in
///     the bay loads with the bay holding it again (the bays themselves are in memory only). The health is the lock holder's, as a vehicle's: it travels to the other players and is saved, so a drone that changes hands
///     does not come back healed.
///     <para>
///     The battery (<see cref="Charge" />) is written by one client at a time: the operator's while somebody flies the drone, the one that recharges it in the dock otherwise. The lights (<see cref="Lights" />) are the
///     operator's: they are sent when the operator switches them and when the flight ends, and every other copy shows them. A part that a report does not know (<see cref="ChargeKnown" /> false,
///     <see cref="LIGHTS_UNKNOWN" />) leaves the server's as it is (<see cref="KeepKnownFrom" />), and a save from before these parts reads them as not known.
///     </para>
/// </summary>
[Serializable]
[DataContract]
public class ScoutDroneMetadata : EntityMetadata
{
    /// <summary>The health of a drone that is not known to be hurt (it has its full health).</summary>
    public const float HEALTH_UNKNOWN = -1f;

    /// <summary>The lights of the drone are not known (a report that says nothing about them, or a save from before they were kept).</summary>
    public const byte LIGHTS_UNKNOWN = 0;

    public const byte LIGHTS_OFF = 1;

    public const byte LIGHTS_ON = 2;

    /// <summary>The Cyclops whose bay holds the drone (whose dock it belongs to, docked or out flying). Null: the drone is in no bay.</summary>
    [DataMember(Order = 1)]
    public NitroxId CyclopsId { get; }

    /// <summary>The drone is in the dock (false: it is out, flown or adrift).</summary>
    [DataMember(Order = 2)]
    public bool Docked { get; }

    /// <summary>The health of the drone (<see cref="HEALTH_UNKNOWN" />: not known, which is full).</summary>
    [DataMember(Order = 3)]
    public float Health { get; }

    /// <summary>The charge of the drone's battery (only when <see cref="ChargeKnown" />).</summary>
    [DataMember(Order = 4)]
    public float Charge { get; }

    /// <summary>The report carries the battery's charge (false: it says nothing about it, which is also what a save from before the battery was kept reads as).</summary>
    [DataMember(Order = 5)]
    public bool ChargeKnown { get; }

    /// <summary>The lights: <see cref="LIGHTS_UNKNOWN" />, <see cref="LIGHTS_OFF" /> or <see cref="LIGHTS_ON" />.</summary>
    [DataMember(Order = 6)]
    public byte Lights { get; }

    [IgnoreConstructor]
    protected ScoutDroneMetadata()
    {
        // Constructor for serialization. Has to be "protected" for json serialization.
    }

    public ScoutDroneMetadata(NitroxId cyclopsId, bool docked, float health = HEALTH_UNKNOWN)
    {
        CyclopsId = cyclopsId;
        Docked = docked;
        Health = health;
    }

    public ScoutDroneMetadata(NitroxId cyclopsId, bool docked, float health, float charge, bool chargeKnown, byte lights)
    {
        CyclopsId = cyclopsId;
        Docked = docked;
        Health = health;
        Charge = chargeKnown && !float.IsNaN(charge) && !float.IsInfinity(charge) ? Math.Max(0f, charge) : 0f;
        ChargeKnown = chargeKnown && !float.IsNaN(charge) && !float.IsInfinity(charge);
        Lights = lights is LIGHTS_OFF or LIGHTS_ON ? lights : LIGHTS_UNKNOWN;
    }

    /// <summary>The lights as a known state, if they are known.</summary>
    public bool TryGetLights(out bool on)
    {
        on = Lights == LIGHTS_ON;
        return Lights != LIGHTS_UNKNOWN;
    }

    public static byte LightsOf(bool on) => on ? LIGHTS_ON : LIGHTS_OFF;

    /// <summary>The same drone in another bay (or none): the health, the battery and the lights stay.</summary>
    public ScoutDroneMetadata WithBay(NitroxId cyclopsId, bool docked)
    {
        return new ScoutDroneMetadata(cyclopsId, docked, Health, Charge, ChargeKnown, Lights);
    }

    /// <summary>Nothing is known of the drone but its bay (a drone in no bay that knows nothing else needs no metadata).</summary>
    public bool KnowsNothingButTheBay => Health == HEALTH_UNKNOWN && !ChargeKnown && Lights == LIGHTS_UNKNOWN;

    /// <summary>
    ///     This report with what it does not know taken from <paramref name="stored" /> (the battery and the lights; the bay and the health are the caller's to decide). A report that knows a part replaces it.
    /// </summary>
    public ScoutDroneMetadata KeepKnownFrom(ScoutDroneMetadata stored)
    {
        bool chargeKnown = ChargeKnown || (stored?.ChargeKnown ?? false);
        float charge = ChargeKnown ? Charge : stored?.Charge ?? 0f;
        byte lights = Lights != LIGHTS_UNKNOWN ? Lights : stored?.Lights ?? LIGHTS_UNKNOWN;
        return new ScoutDroneMetadata(CyclopsId, Docked, Health, charge, chargeKnown, lights);
    }

    public override string ToString()
    {
        return $"[ScoutDroneMetadata CyclopsId: {CyclopsId}, Docked: {Docked}, Health: {Health}, Charge: {(ChargeKnown ? Charge.ToString(System.Globalization.CultureInfo.InvariantCulture) : "unknown")}, Lights: {Lights}]";
    }
}

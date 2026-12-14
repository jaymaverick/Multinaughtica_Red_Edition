namespace Nitrox.Model.Subnautica.Packets;

/// <summary>
///     The half of a bed a player got in from, seen from the bed's entity: <see cref="LEFT" /> is the negative local x. A double bed has room for one player on each side, a narrow bed for one.
/// </summary>
public enum BedSide
{
    LEFT,
    RIGHT
}

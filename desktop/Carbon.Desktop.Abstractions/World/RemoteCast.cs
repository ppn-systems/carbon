// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Adventures.Fishing;

namespace Carbon.Desktop.Abstractions.World;

/// <summary>What was last told of another player's cast (ADR-153), and how long ago.</summary>
/// <param name="Cast">What is seen of it.</param>
/// <param name="TileX">Water tile X of the float.</param>
/// <param name="TileY">Water tile Y of the float.</param>
/// <param name="ItemId">The fish of a catch; 0 otherwise.</param>
/// <param name="Age">Seconds since it was told.</param>
/// <param name="AfterFight">Whether a contest was seen before this end, so that no bite is left to play.</param>
/// <param name="Size">The size of the fish of a catch.</param>
public readonly record struct RemoteCast(
    SeenCast Cast, int TileX, int TileY, ushort ItemId = 0, float Age = 0f, bool AfterFight = false, FishSize Size = FishSize.None)
{
    /// <summary>Gets whether a line is out.</summary>
    public bool IsOut => this.Cast is SeenCast.Thrown or SeenCast.Lying or SeenCast.Fighting;

    /// <summary>
    /// Gets the cast as of what is told now. A number this client does not know changes nothing, and neither does a line
    /// told lying where one is already out.
    /// </summary>
    public RemoteCast Told(SeenCast cast, int tileX, int tileY, ushort itemId, FishSize size = FishSize.None) =>
        cast is SeenCast.None or > SeenCast.Fighting ||
        ((cast == SeenCast.Lying || (cast == SeenCast.Fighting && this.Cast == SeenCast.Fighting)) &&
            this.IsOut && this.TileX == tileX && this.TileY == tileY)
            ? this
            : new RemoteCast(
                cast, tileX, tileY, itemId, AfterFight: cast is SeenCast.Landed or SeenCast.GotAway && this.Cast == SeenCast.Fighting, Size: size);

    /// <summary>
    /// Gets the cast of an angler who walks. A catch walked off with is put away for good, as one's own is; anything else
    /// still plays out on the water.
    /// </summary>
    public RemoteCast Walked() => this.Cast == SeenCast.Landed ? default : this;

    /// <summary>Gets the cast <paramref name="seconds"/> later.</summary>
    public RemoteCast Aged(float seconds) => this.Cast == SeenCast.None ? this : this with { Age = this.Age + seconds };
}

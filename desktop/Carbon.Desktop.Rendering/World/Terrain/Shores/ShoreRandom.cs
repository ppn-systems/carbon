// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Rendering.World.Terrain.Shores;

/// <summary>A small stream of numbers from the seed of one edge, the same in every bake.</summary>
internal struct ShoreRandom(uint seed)
{
    private uint _state = seed | 1u;

    /// <summary>Gets a number from <paramref name="least"/> to <paramref name="most"/>, both ends included.</summary>
    public int Next(int least, int most)
    {
        _state ^= _state << 13;
        _state ^= _state >> 17;
        _state ^= _state << 5;
        return least + (int)(_state % (uint)(most - least + 1));
    }

    /// <summary>Gets <c>true</c> about <paramref name="percent"/> times in a hundred.</summary>
    public bool Chance(int percent) => this.Next(0, 99) < percent;
}

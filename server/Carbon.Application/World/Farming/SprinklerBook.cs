// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;

namespace Carbon.Application.World.Farming;

/// <summary>A sprinkler or its blueprint; a radius of 0 waters nothing.</summary>
internal readonly record struct Sprinkler(ulong OwnerId, int Radius);

/// <summary>
/// The sprinklers of one world by tile (ADR-125), blueprints included, with how many each owner has. Built from the
/// structures and never saved. Call under the world lock.
/// </summary>
internal sealed class SprinklerBook
{
    private readonly Dictionary<(int X, int Y), Sprinkler> _sprinklers = [];
    private readonly Dictionary<ulong, int> _owned = [];

    public int CountOf(ulong ownerId) => _owned.GetValueOrDefault(ownerId);

    public bool TryGet(int tileX, int tileY, out Sprinkler sprinkler) => _sprinklers.TryGetValue((tileX, tileY), out sprinkler);

    /// <summary>Puts or, with <see langword="null"/>, takes away the sprinkler of a tile; returns whether it changed.</summary>
    public bool Set(int tileX, int tileY, Sprinkler? sprinkler)
    {
        bool had = _sprinklers.TryGetValue((tileX, tileY), out Sprinkler old);
        if (had ? sprinkler == old : sprinkler is null)
        {
            return false;
        }

        if (had)
        {
            _owned[old.OwnerId]--;
            _ = _sprinklers.Remove((tileX, tileY));
        }

        if (sprinkler is { } added)
        {
            _sprinklers[(tileX, tileY)] = added;
            _owned[added.OwnerId] = this.CountOf(added.OwnerId) + 1;
        }

        return true;
    }
}

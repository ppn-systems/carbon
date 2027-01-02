// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Core;
using Carbon.Application.World.Entropy;
using Carbon.Economy.Treasure;
using Carbon.Maps.Data;
using Carbon.Primitives.Random;

namespace Carbon.Application.World.Caverns;

/// <summary>
/// Draws what one great rock holds by the strength of its place, with a key of gameplay entropy (ADR-228 D2): neither the
/// world seed nor anything saved says it before the rock breaks.
/// </summary>
internal sealed class GreatRockDraw(WorldTables tables, GameplayEntropy entropy, MineStrength strength)
{
    /// <summary>
    /// Draws for the rock on a tile that breaks on <paramref name="tick"/>; <see langword="false"/> when the table holds
    /// nothing for a great rock.
    /// </summary>
    public bool TryDraw(ulong tick, int tileX, int tileY, out GreatRockContent content, out GreatRockBand band, out float warningSeconds)
    {
        content = default;
        warningSeconds = 0f;
        if (tables.Treasure?.GreatRocks is not { } rocks || !rocks.TryGetBand(strength.At(tileX, tileY).Tier, out band))
        {
            band = null!;
            return false;
        }

        DeterministicRandom random = entropy.KeyAt(tick).CreateRandom(GameplayDomain.GreatRock, tick, (ulong)TileKey.Pack(tileX, tileY));
        content = band.Roll(ref random);
        warningSeconds = rocks.WarningSeconds;
        return true;
    }
}

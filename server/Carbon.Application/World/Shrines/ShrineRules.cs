// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Globalization;
using Carbon.Abstractions.Persistence.Identity;
using Carbon.Application.World.Players;
using Carbon.Application.World.Players.Ports;
using Carbon.Application.World.StatusEffects;
using Carbon.Contracts.Common;
using Carbon.Maps.Props;
using Carbon.Maps.Streaming;

namespace Carbon.Application.World.Shrines;

/// <summary>
/// Which shrine a player may still use today (ADR-126): the prop, the UTC day, the daily limit and the list of shrines
/// used. Call under the world lock.
/// </summary>
internal sealed class ShrineRules(ChunkWorld2D chunkWorld, StatusEffectService statusEffects, ICharacterChanges changes, TimeProvider time)
{
    private const long SecondsPerDay = 86_400L;

    /// <summary>Gets the UTC day number now.</summary>
    public int Today => (int)(time.GetUtcNow().ToUnixTimeSeconds() / SecondsPerDay);

    /// <summary>Gets how long a prayer lasts.</summary>
    public float PrayerSeconds => statusEffects.Catalog.ShrinePrayerSeconds;

    /// <summary>Whether the player may use the shrine on the tile now.</summary>
    public OpStatus Check(PlayerState state, int tileX, int tileY)
    {
        if (!chunkWorld.Props.TryGetPropAt(tileX, tileY, out MapProp prop) || prop.Type != MapPropKind.AncientShrine)
        {
            return OpStatus.NotFound;
        }

        if (state.Shrines.Day != this.Today)
        {
            return OpStatus.Ok;
        }

        string tiles = state.Shrines.Tiles ?? string.Empty;
        if (string.Concat(";", tiles, ";").Contains(string.Concat(";", Encode(tileX, tileY), ";"), StringComparison.Ordinal))
        {
            return OpStatus.Conflict;
        }

        int used = tiles.Length == 0 ? 0 : tiles.AsSpan().Count(';') + 1;
        return used >= statusEffects.Catalog.ShrineDailyLimit ? OpStatus.RateLimited : OpStatus.Ok;
    }

    /// <summary>Adds the shrine on the tile to those the player used today, and marks the character for saving.</summary>
    public void Record(PlayerState state, int tileX, int tileY)
    {
        int today = this.Today;
        string tile = Encode(tileX, tileY);
        state.Shrines = state.Shrines.Day == today && !string.IsNullOrEmpty(state.Shrines.Tiles)
            ? new CharacterShrines(today, string.Concat(state.Shrines.Tiles, ";", tile))
            : new CharacterShrines(today, tile);
        changes.MarkDirty(state, inventoryChanged: false);
    }

    private static string Encode(int tileX, int tileY) => string.Create(CultureInfo.InvariantCulture, $"{tileX},{tileY}");
}

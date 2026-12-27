// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Audio;
using Carbon.Desktop.Abstractions.Events;
using Carbon.Desktop.Rendering.Effects;
using Carbon.Desktop.Rendering.World.Underground;
using Carbon.Graphics.Batching.Common;
using Carbon.Maps.Caverns;
using Carbon.Maps.Caverns.Motherlodes;
using Carbon.Maps.Props;
using Carbon.Maps.Streaming;

namespace Carbon.Desktop.Rendering.Feedback;

/// <summary>
/// What a stage of a motherlode does as it breaks (ADR-194 D8, D9): rubble, sparks of its ore and a crack; and when the
/// noise wakes a pack, dust that falls where it comes out, with a low rumble. Allocates nothing in steady state.
/// </summary>
internal sealed class MotherlodeBreakPresenter(DebrisParticleEmitter debris, PropChipColors colors)
{
    // Nobody comes out nearer than this to a player, so no dust falls there either.
    private const int QuietTiles = 11;

    private const int Sparks = 26;
    private const int DustCells = 34;
    private const float DustHeight = 46f;

    /// <summary>Shows a blow on a motherlode, when it broke a stage off. <paramref name="still"/> leaves only the sound.</summary>
    public void Show(in PropImpactEvent impact, ChunkWorld2D world, Vector2 hero, IWorldSoundSink? sound, bool still)
    {
        if (impact.PropType != MapPropKind.Motherlode || impact.Previous.Type != MapPropKind.Motherlode)
        {
            return;
        }

        int before = MotherlodeStages.Broken(impact.Previous.Destructibility.CurrentDurability, impact.MaxDurability);
        int after = impact.IsDestroyed
            ? MotherlodeStages.Count
            : MotherlodeStages.Broken(impact.CurrentDurability, impact.MaxDurability);
        if (after <= before || world.Generator is not ICavernPocketSites sites ||
            !MotherlodeSites.TryGetAt(sites, impact.TileX, impact.TileY, out MotherlodeSite? site))
        {
            return;
        }

        sound?.OnMotherlodeStage(impact.WorldPosition, WakesBetween(before, after));
        if (still)
        {
            return;
        }

        uint seed = unchecked((uint)((impact.TileX * 19349663) ^ (impact.TileY * 83492791) ^ after));
        ColorRgba ore = MotherlodePalette.Unpack(site.OreColor);
        Vector2 foot = impact.WorldPosition;
        debris.SpawnRubble(MapPropKind.Motherlode, foot + new Vector2(-20f, 4f), 0f, colors);
        debris.SpawnRubble(MapPropKind.Motherlode, foot + new Vector2(22f, 6f), 0.04f, colors);
        debris.SpawnCells(foot, Sparks, ore, ore, 0f, seed, height: 30f);
        if (!impact.IsDestroyed && WakesBetween(before, after))
        {
            this.Warn(site, world.TileSize, hero, seed);
        }
    }

    private void Warn(MotherlodeSite site, float tileSize, Vector2 hero, uint seed)
    {
        ReadOnlySpan<(int X, int Y)> mouths = site.Mouths.Span;
        for (int i = 0; i < mouths.Length; i++)
        {
            Vector2 at = new((mouths[i].X + 0.5f) * tileSize, (mouths[i].Y + 0.5f) * tileSize);
            if (Vector2.DistanceSquared(at, hero) >= QuietTiles * tileSize * QuietTiles * tileSize)
            {
                debris.SpawnDust(at, DustCells / 2, 0f, seed + (uint)i);
                debris.SpawnCells(at, DustCells, JumpDustVfx.DustLight, JumpDustVfx.DustShade, 0f, seed + (uint)(i * 7), height: DustHeight);
            }
        }
    }

    private static bool WakesBetween(int before, int after)
    {
        for (int stage = before + 1; stage <= after; stage++)
        {
            if (MotherlodeStages.WakesPack(stage))
            {
                return true;
            }
        }

        return false;
    }
}

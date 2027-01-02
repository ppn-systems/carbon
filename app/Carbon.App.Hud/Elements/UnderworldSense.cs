// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.App.Abstractions.Configuration.Settings;
using Carbon.App.Abstractions.World.Ports;
using Carbon.App.Ui.Skin;
using Carbon.Maps.Biomes;
using Carbon.Maps.Generators;
using Carbon.Maps.Streaming;

namespace Carbon.App.Hud.Elements;

/// <summary>
/// The one place of the interface that asks whether the hero is in the underworld: from the world and the dread of the
/// place it makes the <see cref="UnderworldMood"/> everything else reads. The mood sets in over <see cref="SetInSeconds"/>
/// and lets go over <see cref="LetGoSeconds"/>; while no world is there (a journey, a lost link) it holds as it was.
/// </summary>
internal sealed class UnderworldSense
{
    /// <summary>Seconds from the surface's look to the full mood.</summary>
    public const float SetInSeconds = 4f;

    /// <summary>Seconds from the full mood back to the surface's look.</summary>
    public const float LetGoSeconds = 2f;

    private float _depth;
    private float _dread;
    private float _seconds;

    /// <summary>Gets the mood of this frame.</summary>
    public UnderworldMood Mood { get; private set; }

    /// <summary>Gets the land of the underworld the hero stands in, or <see langword="null"/> when they are not below.</summary>
    public BiomeKind? Land { get; private set; }

    /// <summary>Gets or sets whether the film of a climb covers the screen: what runs out by itself waits behind it.</summary>
    public bool IsFilmed { get; set; }

    /// <summary>Moves on by one frame.</summary>
    /// <param name="terrain">The world the hero is in.</param>
    /// <param name="dread">How afraid the place is, 0 to 1.</param>
    /// <param name="frameDt">Frame seconds.</param>
    /// <param name="display">The player's motion and flash settings.</param>
    public void Step(IWorldTerrainView terrain, float dread, float frameDt, DisplaySettings display)
    {
        ArgumentNullException.ThrowIfNull(terrain);
        ArgumentNullException.ThrowIfNull(display);
        float dt = MathF.Max(0f, frameDt);
        _seconds += dt;
        if (terrain.TryGetChunkWorld() is ChunkWorld2D world)
        {
            bool below = world.Generator is UnderworldWorldGenerator;
            this.Land = world.Generator is UnderworldWorldGenerator deep
                ? deep.RegionAt(
                    (int)MathF.Floor(terrain.LocalPlayerInterpolatedPosition.X / world.TileSize),
                    (int)MathF.Floor(terrain.LocalPlayerInterpolatedPosition.Y / world.TileSize))
                : null;
            _depth = below
                ? MathF.Min(1f, _depth + (dt / SetInSeconds))
                : MathF.Max(0f, _depth - (dt / LetGoSeconds));
            // It rises as the dread does and falls no faster than the mood lets go: a death ends the dread at once, and the mood
            // still takes LetGoSeconds to let it go.
            _dread = MathF.Max(below ? dread : 0f, _dread - (dt / LetGoSeconds));
        }

        this.Mood = new UnderworldMood(_depth, _dread, _seconds, display.ReduceMotion, display.ReduceFlashes);
    }
}

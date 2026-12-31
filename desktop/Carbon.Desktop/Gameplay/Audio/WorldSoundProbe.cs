// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Abstractions.World.Views;
using Carbon.Desktop.Audio;
using Carbon.Desktop.Audio.Tracking;
using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Desktop.Hud.Elements;
using Carbon.Desktop.Rendering.Common;
using Carbon.Items.Containers;
using Carbon.Maps.Biomes;
using Carbon.Maps.Building;
using Carbon.Maps.Streaming;

namespace Carbon.Desktop.Gameplay.Audio;

/// <summary>
/// Reads the world state the audio director needs from the session once per frame (ADR-057), one look per question, and hands each
/// the ports it reads. Read only and allocation-free after construction.
/// </summary>
internal sealed class WorldSoundProbe
{
    private readonly GoodsLook _goods = new();
    private readonly ResultsLook _results = new();
    private readonly SurroundingsLook _surroundings = new();
    private readonly PasserLook _passers = new();

    /// <summary>Takes note that the hero asked for this recipe, so that the arrival of its goods is heard.</summary>
    public void CraftAsked(IWorldSession session, ushort recipeId)
    {
        ArgumentNullException.ThrowIfNull(session);
        _goods.CraftAsked(session, recipeId);
    }

    /// <summary>Builds this frame's snapshot.</summary>
    /// <param name="session">The world session.</param>
    /// <param name="hud">HUD window state.</param>
    /// <param name="listener">Camera centre.</param>
    /// <param name="night">Whether it is night.</param>
    /// <param name="rain">Rain intensity.</param>
    /// <param name="still">Whether motion is reduced, so that a cast has no flight to wait for.</param>
    /// <param name="dt">Seconds since the last frame.</param>
    /// <returns>The snapshot.</returns>
    public WorldSoundFrame Read(IWorldSession session, HudUiState hud, Vector2 listener, bool night, float rain, bool still = false, float dt = 0f)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(hud);
        Vector2 player = session.LocalPlayerInterpolatedPosition;
        ChunkWorld2D world = session.ChunkWorld;
        float tileSize = world.TileSize;
        int ptx = (int)MathF.Floor(player.X / tileSize);
        int pty = (int)MathF.Floor(player.Y / tileSize);
        BuildingGrid buildings = world.Buildings;
        ReadOnlySpan<ItemSlot> bag = _goods.Look(session, dt);
        HudWindow? window = hud.Windows.Current;
        FishingView line = session.Fishing.View;
        (uint Count, Vector2 Where) lightning = session.Lightning.Landed();
        int shots = _surroundings.CopySky(session.Season);
        BiomeKind ground = world.Ground.PeekTile(ptx, pty).Biome;
        return new WorldSoundFrame
        {
            Listener = listener,
            Stance = HeroLook.Stance(
                new FigureViews(session, session, session, session.Season), new HeroViews(session, session.Rift), session, player, buildings, (ptx, pty), ground),
            Health = new HeroHealth(session.LocalPlayerHealth, session.LocalPlayerMaxHealth, session.Death.View is not null),
            Purse = PurseLook.Of(session, session, session, bag),
            Results = _results.Of(window, session.Parties, session.Forge, session.Repair),
            Around = _surroundings.Around(session, session, buildings, (ptx, pty), night, rain, ground, lightning),
            Line = SurroundingsLook.Line(session.Fishing, line, tileSize, still),
            Fireworks = _surroundings.Sky(shots),
            Passers = _passers.Look(session, session, listener),
            Made = _goods.Made(session.Smelting),
        };
    }
}

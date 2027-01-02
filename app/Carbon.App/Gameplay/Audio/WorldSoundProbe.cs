// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.App.Abstractions.Session;
using Carbon.App.Abstractions.World.Ports;
using Carbon.App.Abstractions.World.Views;
using Carbon.App.Audio;
using Carbon.App.Audio.Tracking;
using Carbon.App.Hud.Common.Frames;
using Carbon.App.Hud.Elements;
using Carbon.App.Rendering.Common;
using Carbon.Items.Containers;
using Carbon.Maps.Biomes;
using Carbon.Maps.Building;
using Carbon.Maps.Generators;
using Carbon.Maps.Landmarks;
using Carbon.Maps.Streaming;

namespace Carbon.App.Gameplay.Audio;

/// <summary>
/// Reads the world state the audio director needs once per frame (ADR-057), one look per question, and hands each the ports it
/// reads when it is built. Read only and allocation-free after construction.
/// </summary>
internal sealed class WorldSoundProbe
{
    private readonly IWorldTerrainView _terrain;
    private readonly IWorldCombatView _combat;
    private readonly IWorldEconomyView _economy;
    private readonly FigureViews _figure;
    private readonly HeroViews _own;
    private readonly GoodsLook _goods;
    private readonly ResultsLook _results;
    private readonly SurroundingsLook _surroundings;
    private readonly PasserLook _passers;

    public WorldSoundProbe(IWorldSession session)
    {
        ArgumentNullException.ThrowIfNull(session);
        _terrain = session;
        _combat = session;
        _economy = session;
        _figure = new FigureViews(session, session, session, session.Season);
        _own = new HeroViews(session, session.Rift);
        _goods = new GoodsLook(session, session.Smelting);
        _results = new ResultsLook(session.Parties, session.Forge, session.Repair);
        _surroundings = new SurroundingsLook(session, session, session.Season);
        _passers = new PasserLook(session, session);
    }

    /// <summary>Takes note that the hero asked for this recipe, so that the arrival of its goods is heard.</summary>
    public void CraftAsked(ushort recipeId) => _goods.CraftAsked(recipeId);

    /// <summary>Builds this frame's snapshot.</summary>
    /// <param name="hud">HUD window state.</param>
    /// <param name="listener">Camera centre.</param>
    /// <param name="night">Whether it is night.</param>
    /// <param name="rain">Rain intensity.</param>
    /// <param name="still">Whether motion is reduced, so that a cast has no flight to wait for.</param>
    /// <param name="dt">Seconds since the last frame.</param>
    /// <returns>The snapshot.</returns>
    public WorldSoundFrame Read(HudState hud, Vector2 listener, bool night, float rain, bool still = false, float dt = 0f)
    {
        ArgumentNullException.ThrowIfNull(hud);
        Vector2 player = _terrain.LocalPlayerInterpolatedPosition;
        ChunkWorld2D world = _terrain.ChunkWorld;
        float tileSize = world.TileSize;
        int ptx = (int)MathF.Floor(player.X / tileSize);
        int pty = (int)MathF.Floor(player.Y / tileSize);
        BuildingGrid buildings = world.Buildings;
        ReadOnlySpan<ItemSlot> bag = _goods.Look(dt);
        InGameWindow? window = hud.Windows.Current;
        FishingView line = _terrain.Fishing.View;
        (uint Count, Vector2 Where) lightning = _terrain.Hazards.Lightning.Landed();
        int shots = _surroundings.CopySky();
        BiomeKind ground = world.Ground.PeekTile(ptx, pty).Biome;
        return new WorldSoundFrame
        {
            Listener = listener,
            Stance = HeroLook.Stance(in _figure, in _own, _economy, player, buildings, (ptx, pty), ground),
            Health = new HeroHealth(_combat.LocalPlayerHealth, _combat.LocalPlayerMaxHealth, _combat.Death.IsDown),
            Purse = PurseLook.Of(_terrain, _combat, _economy, bag),
            Results = _results.Of(window),
            Around = _surroundings.Around(buildings, (ptx, pty), night, rain, ground, lightning),
            Line = _surroundings.Line(line, tileSize, still),
            Fireworks = _surroundings.Sky(shots),
            Charges = _surroundings.Charges(),
            Passers = _passers.Look(listener),
            Made = _goods.Made(),
            Shaft = ShaftOf(world, ptx, pty),
        };
    }

    // The deep shaft of the mine the hero stands in: a mine is one cell, so no other's can be heard.
    internal static Vector2? ShaftOf(ChunkWorld2D world, int tileX, int tileY)
    {
        if (world.Generator is not CavernWorldGenerator mines)
        {
            return null;
        }

        (int cellX, int cellY) = CaveEntranceResolver.CellOfTile(tileX, tileY);
        return mines.TryGetDeepShaft(cellX, cellY, out (int TileX, int TileY) at)
            ? new Vector2(at.TileX + 0.5f, at.TileY + 0.5f) * world.TileSize
            : null;
    }
}

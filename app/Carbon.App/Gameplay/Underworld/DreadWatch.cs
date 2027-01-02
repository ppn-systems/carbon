// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.App.Abstractions.Connection;
using Carbon.App.Abstractions.World.Exploration;
using Carbon.App.Abstractions.World.Ports;
using Carbon.App.Abstractions.World.Views;
using Carbon.App.Rendering.Atmospherics;
using Carbon.App.Rendering.Atmospherics.Dread;
using Carbon.Contracts.Entities.Attacks;
using Carbon.Contracts.Entities.Presence;
using Carbon.Contracts.Maps.Building;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Generators;
using Carbon.Maps.Landmarks;
using Carbon.Maps.Streaming;

namespace Carbon.App.Gameplay.Underworld;

/// <summary>
/// Reads what the dread of the underworld goes by, once a frame, and answers what is to be shown and heard of it. It
/// only reads the session: nothing of the world changes, and nothing is sent. Allocation-free.
/// </summary>
internal sealed class DreadWatch(
    IWorldTerrainView terrain, IWorldCombatView combat, IWorldInventoryView inventory, IConnectionStatus connection, uint chance) : IHeroDread
{
    // In tiles: others this near are company, a monster this near is a fight.
    private const float CompanyTiles = 14f;
    private const float FightTiles = 8f;
    private const float FireTiles = 5;

    // A creature that lies hidden is heard from within this.
    private const float HeardTiles = 16f;

    // Faster than this, in tiles a second, the hero walks.
    private const float WalkingTiles = 1.5f;

    // A blow taken keeps the fight on this long.
    private const float FightSeconds = 8f;

    // The light of the small lantern everybody has under the ground, and what a torch adds to be wholly lit.
    private const float LanternRadius = 130f;
    private const float TorchAdds = 140f;

    private readonly DreadSigns _signs = new(chance);
    private readonly DreadGround _ground = new();
    private Dread _dread;
    private Vector2 _before;
    private Vector2 _facing;
    private string? _world;
    private float _health;
    private float _fight;
    private float _sinceAscent;
    private float _ascentTiles = float.PositiveInfinity;

    /// <inheritdoc/>
    public Dread Current => _dread;

    /// <summary>Gets what is shown and heard of the dread now.</summary>
    public DreadView View { get; private set; }

    /// <summary>Lets <paramref name="seconds"/> pass.</summary>
    /// <param name="aim">Where the hero aims, in world units.</param>
    /// <param name="seconds">How much time has passed.</param>
    public void Advance(Vector2 aim, float seconds)
    {
        ChunkWorld2D? world = terrain.TryGetChunkWorld();
        if (world?.Generator is not UnderworldWorldGenerator deep || combat.Death.IsDown || connection.LinkState != SessionLinkState.Online)
        {
            this.Forget();
            return;
        }

        float tile = world.TileSize;
        Vector2 hero = terrain.LocalPlayerInterpolatedPosition;
        if (!string.Equals(_world, terrain.WorldId, StringComparison.Ordinal))
        {
            this.Forget();
            _world = terrain.WorldId;
            _before = hero;
            _health = combat.LocalPlayerHealth;
        }

        Vector2 step = hero - _before;
        _before = hero;
        float stride = WalkingTiles * tile * seconds;
        bool walking = seconds > 0f && step.LengthSquared() > stride * stride;
        if (walking)
        {
            _facing = Vector2.Normalize(step);
        }

        bool hurt = combat.LocalPlayerHealth < _health - 0.5f;
        _health = combat.LocalPlayerHealth;
        _fight = hurt ? FightSeconds : Math.Max(0f, _fight - seconds);
        Look(terrain.RemoteEntities, hero, tile, out bool company, out bool monster);
        Vector2? hidden = Hidden(terrain.RemoteEntities, hero, HeardTiles * tile);
        _sinceAscent -= seconds;
        if (_sinceAscent <= 0f)
        {
            _sinceAscent = 0.5f;
            _ascentTiles = AscentTiles(deep, hero / tile);
        }

        float radius = PlayerLightResolver.Resolve(inventory, combat, underground: true).Radius;
        bool fighting = monster || _fight > 0f;
        int tileX = (int)MathF.Floor(hero.X / tile);
        int tileY = (int)MathF.Floor(hero.Y / tile);
        DreadSurroundings around = new(
            true, _ascentTiles, (radius - LanternRadius) / TorchAdds, company, ByFire(world, tileX, tileY), fighting, hurt);
        _dread = _dread.After(in around, seconds);

        _ground.Take(world, terrain.RemoteEntities, aim);
        SignSurroundings near = new(deep.RegionAt(tileX, tileY), hero, _facing, tile, radius, walking, fighting);
        _signs.Advance(in near, _dread.Level, _ground, seconds);
        this.View = new DreadView(true, _dread.Level, _signs.Current, _signs.Silent, hidden);
    }

    // Above ground, dead, gone or cut off: no dread, and the calm begins anew.
    private void Forget()
    {
        _dread = default;
        _signs.Reset();
        _world = null;
        _fight = 0f;
        _sinceAscent = 0f;
        this.View = default;
    }

    private static void Look(IReadOnlyList<RemoteEntityView> others, Vector2 hero, float tile, out bool company, out bool monster)
    {
        company = false;
        monster = false;
        for (int i = 0; i < others.Count; i++)
        {
            RemoteEntityView other = others[i];
            float distance = Vector2.DistanceSquared(other.Position, hero);
            if (other.Kind == EntityKind.Player)
            {
                company |= distance <= CompanyTiles * CompanyTiles * tile * tile;
            }
            else if (other.Kind == EntityKind.Monster)
            {
                // One that winds up against the hero is a fight however far off it is seen.
                monster |= distance <= FightTiles * FightTiles * tile * tile ||
                    (other.Attack.Phase == AttackPhase.Windup && DreadGround.Covers(in other, hero, tile));
            }
        }
    }

    // Where the nearest creature that really lies hidden is (docs/art/dread.md rule 8): one that lies in wait, or the one
    // that follows before it is struck (ADR-231 D8).
    private static Vector2? Hidden(IReadOnlyList<RemoteEntityView> others, Vector2 hero, float reach)
    {
        Vector2? nearest = null;
        float best = reach * reach;
        for (int i = 0; i < others.Count; i++)
        {
            RemoteEntityView other = others[i];
            float distance = Vector2.DistanceSquared(other.Position, hero);
            if (other.Kind == EntityKind.Monster && (other.VisualEffects & ActorVisualEffectMask.Hidden) != 0 &&
                other.CurrentHealth > 0f && distance <= best)
            {
                best = distance;
                nearest = other.Position;
            }
        }

        return nearest;
    }

    // How far the nearest ascent of the cells about the hero is, as the rim of the minimap points to it.
    private static float AscentTiles(IDeepShaftSites ascents, Vector2 hero)
    {
        (int cellX, int cellY) = CaveEntranceResolver.CellOfTile((int)MathF.Floor(hero.X), (int)MathF.Floor(hero.Y));
        float nearest = float.PositiveInfinity;
        for (int dy = -1; dy <= 1; dy++)
        {
            for (int dx = -1; dx <= 1; dx++)
            {
                if (ascents.TryGetDeepShaft(cellX + dx, cellY + dy, out (int TileX, int TileY) at))
                {
                    nearest = Math.Min(nearest, Vector2.Distance(hero, new Vector2(at.TileX + 0.5f, at.TileY + 0.5f)));
                }
            }
        }

        return nearest;
    }

    private static bool ByFire(ChunkWorld2D world, int tileX, int tileY)
    {
        for (int dy = -(int)FireTiles; dy <= FireTiles; dy++)
        {
            for (int dx = -(int)FireTiles; dx <= FireTiles; dx++)
            {
                if (world.Buildings.TryGetStructure(tileX + dx, tileY + dy, out StructureTile structure) &&
                    structure.Type == StructureKind.Campfire)
                {
                    return true;
                }
            }
        }

        return false;
    }
}

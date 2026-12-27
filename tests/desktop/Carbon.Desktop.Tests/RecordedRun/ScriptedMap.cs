// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Numerics;
using Carbon.Contracts.Maps.Building;
using Carbon.Desktop.Abstractions.Events;
using Carbon.Desktop.Abstractions.Hud;
using Carbon.Desktop.Networking.Session;
using Carbon.Maps.Building.Construction;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;
using Carbon.Maps.Generators;
using Carbon.Maps.Props;
using Carbon.Maps.Streaming;
using FluentAssertions;

namespace Carbon.Desktop.Tests.RecordedRun;

/// <summary>The server's side of the map: what it holds of the chunks it sends again, on the same generated ground.</summary>
internal sealed class ScriptedMap
{
    private readonly ChunkWorld2D _world = new(new ProceduralWorldGenerator(50501UL));
    private readonly Dictionary<(int X, int Y), StructureTile> _pieces = [];
    private readonly Dictionary<(int X, int Y), StructureKind> _sites = [];

    public float TileSize => _world.TileSize;

    public void Place(int x, int y, StructureKind kind)
    {
        _world.UpdateAroundPosition(new Vector2(x, y) * _world.TileSize, chunkRadius: 1, evictionRadius: 8);
        _world.Buildings.ForcePlaceStructure(x, y, kind);
        _world.Buildings.TryGetStructure(x, y, out StructureTile tile).Should().BeTrue();
        _pieces[(x, y)] = tile;
    }

    public void Remove(int x, int y) => _ = _pieces.Remove((x, y));

    public void Site(int x, int y, StructureKind kind) => _sites[(x, y)] = kind;

    public void RemoveSite(int x, int y) => _ = _sites.Remove((x, y));

    /// <summary>Gets what the server says of a chunk now.</summary>
    public ChunkDelta Delta(int chunkX, int chunkY)
    {
        ChunkDelta delta = new(chunkX, chunkY);
        foreach (((int x, int y), StructureTile tile) in _pieces.Where(p => In(p.Key, chunkX, chunkY)))
        {
            delta.Buildings.SetStructure(x - (chunkX * Chunk2D.Size), y - (chunkY * Chunk2D.Size), in tile);
        }

        foreach (((int x, int y), StructureKind kind) in _sites.Where(p => In(p.Key, chunkX, chunkY)))
        {
            delta.Buildings.SetSite(
                x - (chunkX * Chunk2D.Size),
                y - (chunkY * Chunk2D.Size),
                new ConstructionSite(kind, StructureRotation.North, 0UL, new Footprint(x, y, 1, 1)));
        }

        return delta;
    }

    /// <summary>Gets the first tile, row by row from the spawn, whose prop matches.</summary>
    public (int X, int Y) Find(Func<MapProp, bool> matches)
    {
        _world.UpdateAroundPosition(Vector2.Zero, chunkRadius: 3, evictionRadius: 8);
        for (int y = -90; y < 90; y++)
        {
            for (int x = -90; x < 90; x++)
            {
                if (_world.Props.TryGetPropAt(x, y, out MapProp prop) && matches(prop))
                {
                    return (x, y);
                }
            }
        }

        throw new InvalidOperationException("the ground has no such prop");
    }

    private static bool In((int X, int Y) tile, int chunkX, int chunkY) =>
        Chunk2D.ToChunkCoord(tile.X) == chunkX && Chunk2D.ToChunkCoord(tile.Y) == chunkY;
}

/// <summary>Everything the session hands to the renderer and the HUD since the last time, one line each.</summary>
internal static class SessionDrains
{
    public static List<string> DrainAll(this MultiplayerSession session)
    {
        List<string> lines = [];
        List<(int ChunkX, int ChunkY)> whole = [];
        List<(int ChunkX, int ChunkY)> maps = [];
        List<(int ChunkX, int ChunkY)> meshes = [];
        List<(int ChunkX, int ChunkY)> tiles = [];
        session.ChunkChanges.DrainDirtyChunks(whole);
        session.ChunkChanges.DrainChangedChunks(maps, meshes, tiles);
        Add(lines, "chunks", whole);
        Add(lines, "maps", maps);
        Add(lines, "meshes", meshes);
        Add(lines, "tiles", tiles);

        List<PropImpactEvent> impacts = [];
        session.Events.DrainPropImpactEvents(impacts);
        lines.AddRange(impacts.Select(static i => string.Create(CultureInfo.InvariantCulture,
            $"impact {i.TileX} {i.TileY} {i.PropType} {i.Category} dealt {i.DamageDealt:0.##} left {i.CurrentDurability:0.##}/{i.MaxDurability:0.##} tier {i.HarvestTier}{(i.IsDestroyed ? " destroyed" : string.Empty)}{(i.WasTierBlocked ? " blocked" : string.Empty)} {i.Structure} {i.Material}")));

        List<HudNotice> notices = [];
        session.Events.DrainHudNotifications(notices);
        lines.AddRange(notices.Select(static n => $"notice {n.Tone} {n.Text}"));

        List<CombatFeedbackEvent> numbers = [];
        session.Events.DrainCombatEvents(numbers);
        lines.AddRange(numbers.Select(static n => string.Create(CultureInfo.InvariantCulture,
            $"number {n.Label} {n.Amount} at {n.WorldPosition.X} {n.WorldPosition.Y}")));
        return lines;
    }

    private static void Add(List<string> lines, string name, List<(int ChunkX, int ChunkY)> chunks)
    {
        if (chunks.Count > 0)
        {
            lines.Add(name + " " + string.Join(' ', chunks.Select(static c => string.Create(CultureInfo.InvariantCulture, $"{c.ChunkX},{c.ChunkY}"))));
        }
    }
}

// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Application.World.Core;
using Carbon.Contracts.Common.Worlds;
using Carbon.Contracts.Maps.Building;
using Carbon.Maps.Worlds;

namespace Carbon.Application.World;

/// <summary>The ways out of every world, listed once when the worlds are built (ADR-227 D3).</summary>
internal sealed class WorldPassages
{
    private readonly Dictionary<string, List<WorldPassage>> _byWorld = new(StringComparer.OrdinalIgnoreCase);

    private WorldPassages()
    {
    }

    /// <summary>
    /// Lists the ways of the worlds: the cave mouths between a surface and the mine on the same terrain, the shafts between
    /// a mine and the underworld on it, and the balloons to wherever the catalogue says the balloons of a world fly.
    /// </summary>
    public static WorldPassages Of(WorldTemplateCatalog catalog, IReadOnlyList<AuthoritativeWorld> worlds)
    {
        WorldPassages passages = new();
        for (int i = 0; i < worlds.Count; i++)
        {
            AuthoritativeWorld upper = worlds[i];
            if (upper.WorldKind == WorldKind.Overworld)
            {
                passages.Join(upper, worlds, WorldTraits.GrowsCaverns, StructureKind.CaveEntrance, StructureKind.CaveExit);
            }
            else if (WorldTraits.GrowsCaverns(upper.GeneratorKind))
            {
                passages.Join(upper, worlds, WorldTraits.GrowsUnderworld, StructureKind.DeepShaft, StructureKind.DeepAscent);
            }
        }

        for (int i = 0; i < catalog.All.Count; i++)
        {
            WorldTemplate template = catalog.All[i];
            for (int p = 0; p < template.Portals.Count; p++)
            {
                passages.Add(template.WorldId, StructureKind.AirshipBalloon, template.Portals[p].TargetWorldId);
            }
        }

        return passages;
    }

    /// <summary>Finds the way from one world to another; a cave mouth goes before a balloon.</summary>
    public bool TryFind(string fromWorldId, string targetWorldId, out WorldPassage passage)
    {
        if (_byWorld.TryGetValue(fromWorldId, out List<WorldPassage>? ways))
        {
            for (int i = 0; i < ways.Count; i++)
            {
                if (string.Equals(ways[i].TargetWorldId, targetWorldId, StringComparison.OrdinalIgnoreCase))
                {
                    passage = ways[i];
                    return true;
                }
            }
        }

        passage = default;
        return false;
    }

    // The way down from a world to each world below it on its terrain, and the way back up.
    private void Join(
        AuthoritativeWorld upper, IReadOnlyList<AuthoritativeWorld> worlds, Func<string, bool> liesBelow,
        StructureKind down, StructureKind up)
    {
        for (int i = 0; i < worlds.Count; i++)
        {
            AuthoritativeWorld lower = worlds[i];
            if (liesBelow(lower.GeneratorKind) && OnOneTerrain(upper, lower))
            {
                this.Add(upper.WorldId, down, lower.WorldId);
                this.Add(lower.WorldId, up, upper.WorldId);
            }
        }
    }

    /// <summary>Finds the surface the mouths of a mine open onto.</summary>
    public bool TryFindSurface(string mineWorldId, out string surfaceWorldId)
    {
        if (_byWorld.TryGetValue(mineWorldId, out List<WorldPassage>? ways))
        {
            for (int i = 0; i < ways.Count; i++)
            {
                if (ways[i].Structure == StructureKind.CaveExit)
                {
                    surfaceWorldId = ways[i].TargetWorldId;
                    return true;
                }
            }
        }

        surfaceWorldId = string.Empty;
        return false;
    }

    // What the entrances of a terrain are kept by (CaveEntranceBook).
    private static bool OnOneTerrain(AuthoritativeWorld a, AuthoritativeWorld b) =>
        a.WorldSeed == b.WorldSeed && a.Frequency == b.Frequency && a.TileSize == b.TileSize;

    private void Add(string fromWorldId, StructureKind structure, string targetWorldId)
    {
        if (!_byWorld.TryGetValue(fromWorldId, out List<WorldPassage>? ways))
        {
            ways = [];
            _byWorld.Add(fromWorldId, ways);
        }

        ways.Add(new WorldPassage(structure, targetWorldId));
    }
}

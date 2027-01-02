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
    /// Lists the ways of the worlds: the cave mouths between a surface and the mine on the same terrain, and the balloons to
    /// wherever the catalogue says the balloons of a world fly.
    /// </summary>
    public static WorldPassages Of(WorldTemplateCatalog catalog, IReadOnlyList<AuthoritativeWorld> worlds)
    {
        WorldPassages passages = new();
        for (int i = 0; i < worlds.Count; i++)
        {
            AuthoritativeWorld surface = worlds[i];
            for (int j = 0; surface.WorldKind == WorldKind.Overworld && j < worlds.Count; j++)
            {
                AuthoritativeWorld mine = worlds[j];
                if (WorldTraits.GrowsCaverns(mine.GeneratorKind) && OnOneTerrain(surface, mine))
                {
                    passages.Add(surface.WorldId, StructureKind.CaveEntrance, mine.WorldId);
                    passages.Add(mine.WorldId, StructureKind.CaveExit, surface.WorldId);
                }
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

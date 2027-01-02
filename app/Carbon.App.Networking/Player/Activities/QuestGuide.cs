// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using System.Threading;
using System.Threading.Tasks;
using Carbon.App.Abstractions.World.Activities.Runs;
using Carbon.Contracts.Maps.Travel;
using Carbon.Maps.Biomes;
using Carbon.Maps.Generators;
using Carbon.Maps.Data;
using Carbon.Maps.Worlds;
using Carbon.Progression.Quests;

namespace Carbon.App.Networking.Player.Activities;

/// <summary>
/// Marks a goal that has no fixed place (ADR-122 D3): the nearest listed biome or cave entrance of the public terrain,
/// searched off the frame and kept until the quest or world changes, the player moved <see cref="SearchAgainTiles"/>,
/// or stands in the area with the goal unfinished. A goal is marked by its kind: a <c>Reach</c> quest names its biome,
/// a bounty marks the nearest village, which has a board, and any other quest lists <see cref="QuestDefinition.Guide"/>. In Skyhaven the way to the Overworld is marked.
/// Called from the frame; only the search runs elsewhere.
/// </summary>
internal sealed class QuestGuide
{
    /// <summary>How far the player moves before the goal is searched again, in tiles.</summary>
    public const float SearchAgainTiles = 200f;

    // How many cells of cave entrances around the player cover the search radius.
    private const int CaveCells = (BiomeAreaSearch.MaxRadius / Carbon.Maps.Landmarks.CaveEntranceResolver.CellSize) + 1;

    // How many landmark sites around the player are searched for a village.
    private const int VillageSites = 8;

    private static readonly uint s_underground = Underground();

    private IWorldGenerator? _generator;
    private QuestDefinition? _quest;
    private uint _biomes;
    private bool _caves;
    private bool _village;
    private Search? _search;
    private bool _inside;

    /// <summary>Gets the search that is running or done (tests wait for it).</summary>
    internal Task Pending => _search?.Task ?? Task.CompletedTask;

    /// <summary>Drops the mark and stops a search: there is no unfinished goal to point at.</summary>
    public void Reset()
    {
        _search?.Stop();
        _search = null;
        _quest = null;
        _generator = null;
        _inside = false;
    }

    /// <summary>Gets the mark of <paramref name="quest"/> in the world of <paramref name="generator"/>, starting a search when one is due.</summary>
    public bool TryGet(IWorldGenerator generator, QuestDefinition quest, Vector2 playerTile, out QuestMarker marker)
    {
        ArgumentNullException.ThrowIfNull(generator);
        ArgumentNullException.ThrowIfNull(quest);
        marker = default;
        if (!ReferenceEquals(generator, _generator) || !ReferenceEquals(quest, _quest))
        {
            this.Reset();
            _generator = generator;
            _quest = quest;
            (_biomes, _caves) = Goal(quest);
            _village = quest.Kind == QuestGoalKind.Bounty;
        }

        if (_biomes == 0U && !_caves && !_village)
        {
            return false;
        }

        if (generator is SkyhavenGenerator)
        {
            return TryGetPortal(out marker);
        }

        if (generator is not ProceduralWorldGenerator overworld)
        {
            return false;
        }

        this.SearchWhenDue(overworld, playerTile);
        if (_search is not { } search || Volatile.Read(ref search.Found) is not { } found)
        {
            return false;
        }

        marker = found.Marker;
        return true;
    }

    // The wanted biomes of a quest. Land under the ground is not seen from above: the entrance is marked instead.
    internal static (uint Biomes, bool Caves) Goal(QuestDefinition quest)
    {
        uint biomes = 0U;
        if (quest.Kind == QuestGoalKind.Reach)
        {
            biomes |= Named(quest.Target);
        }

        for (int i = 0; i < quest.Guide.Count; i++)
        {
            biomes |= Named(quest.Guide[i]);
        }

        uint surface = biomes & ~s_underground;
        return (surface, biomes != 0U && surface == 0U);
    }

    private static uint Underground()
    {
        uint biomes = 0U;
        foreach (BiomeKind biome in Enum.GetValues<BiomeKind>())
        {
            biomes |= BiomeLand.IsUnderground(biome) ? BiomeAreaSearch.Bit(biome) : 0U;
        }

        return biomes;
    }

    private static uint Named(string name) => Enum.TryParse(name, out BiomeKind biome) ? BiomeAreaSearch.Bit(biome) : 0U;

    private static bool TryGetPortal(out QuestMarker marker)
    {
        marker = default;
        foreach (WorldTemplate template in Skyhaven.Templates.All)
        {
            if (!string.Equals(template.WorldId, WorldPortalTargets.Skyhaven, StringComparison.Ordinal))
            {
                continue;
            }

            foreach (WorldPortalLink portal in template.Portals)
            {
                if (string.Equals(portal.TargetWorldId, WorldPortalTargets.Overworld, StringComparison.Ordinal))
                {
                    marker = new QuestMarker(portal.TileX, portal.TileY, QuestMarkerKind.Portal);
                    return true;
                }
            }
        }

        return false;
    }

    private void SearchWhenDue(ProceduralWorldGenerator overworld, Vector2 playerTile)
    {
        bool due = _search is null;
        if (_search is { } last)
        {
            if (!last.Task.IsCompleted)
            {
                return;
            }

            bool inside = Volatile.Read(ref last.Found) is { } found &&
                Vector2.DistanceSquared(playerTile, new Vector2(found.Marker.TileX, found.Marker.TileY)) <= QuestMarker.AreaRadiusTiles * QuestMarker.AreaRadiusTiles;
            // Once per arrival, not on every frame spent there.
            due = (inside && !_inside) || Vector2.DistanceSquared(playerTile, last.Origin) >= SearchAgainTiles * SearchAgainTiles;
            _inside = inside;
        }

        if (due)
        {
            this.StartSearch(overworld, playerTile);
        }
    }

    // Apart from the check above, so that its closure is only allocated when a search starts.
    private void StartSearch(ProceduralWorldGenerator overworld, Vector2 playerTile)
    {
        Search search = new(playerTile) { Found = _search?.Found };
        uint biomes = _biomes;
        bool caves = _caves;
        bool village = _village;
        int x = (int)MathF.Floor(playerTile.X);
        int y = (int)MathF.Floor(playerTile.Y);
        search.Task = Task.Run(() =>
        {
            Result? result = village ? FindVillage(overworld, x, y) : Find(overworld, biomes, caves, x, y, search.IsStopped);
            if (!search.IsStopped())
            {
                Volatile.Write(ref search.Found, result);
            }
        });
        _search = search;
    }

    private static Result? FindVillage(ProceduralWorldGenerator overworld, int x, int y) =>
        overworld.Landmarks.TryFindNearestVillage(x, y, VillageSites, out PointOfInterest village)
            ? new Result(new QuestMarker(village.TileX, village.TileY, QuestMarkerKind.Village))
            : null;

    private static Result? Find(ProceduralWorldGenerator overworld, uint biomes, bool caves, int x, int y, Func<bool> cancelled)
    {
        if (caves)
        {
            return overworld.Caves.TryFindNearest(x, y, CaveCells, out Carbon.Maps.Caverns.CaveEntranceSite site) &&
                Vector2.DistanceSquared(new Vector2(x, y), new Vector2(site.TileX, site.TileY)) <= (float)BiomeAreaSearch.MaxRadius * BiomeAreaSearch.MaxRadius
                    ? new Result(new QuestMarker(site.TileX, site.TileY, QuestMarkerKind.Cave))
                    : null;
        }

        return BiomeAreaSearch.TryFindNearest(overworld, biomes, x, y, cancelled, out int tileX, out int tileY)
            ? new Result(new QuestMarker(tileX, tileY, QuestMarkerKind.Area, overworld.SampleTile(tileX, tileY).Biome))
            : null;
    }

    private static class Skyhaven
    {
        public static WorldTemplateCatalog Templates { get; } = WorldTemplateCatalog.LoadEmbedded();
    }

    private sealed record Result(QuestMarker Marker);

    private sealed class Search(Vector2 origin)
    {
        public Result? Found;

        private volatile bool _stopped;

        public Vector2 Origin { get; } = origin;

        public void Stop() => _stopped = true;

        public bool IsStopped() => _stopped;

        public Task Task { get; set; } = Task.CompletedTask;
    }
}

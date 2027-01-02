// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.App.Abstractions.Localization;
using Carbon.App.Abstractions.World.Ports;
using Carbon.App.Hud.Status.Targeting;
using Carbon.Contracts.Maps.Building;
using Carbon.Maps.Landmarks;
using Carbon.Maps.Landmarks.Places;
using Carbon.Maps.Underworld;
using Carbon.Primitives.Hashing;

namespace Carbon.App.Hud.Elements.Notices;

/// <summary>What is carved on a stone of a ruin below: a home, a miners' camp or a temple (ADR-227 D12).</summary>
internal sealed class RuinWritingElement(HudSurface surface, IWorldTerrainView terrain) : CaptionElement(surface, terrain)
{
    /// <summary>How many writings each kind of ruin has.</summary>
    public const int Writings = 4;

    private static readonly string[] s_homes =
        ["ruin_words.home_1", "ruin_words.home_2", "ruin_words.home_3", "ruin_words.home_4"];

    private static readonly string[] s_camps =
        ["ruin_words.camp_1", "ruin_words.camp_2", "ruin_words.camp_3", "ruin_words.camp_4"];

    private static readonly string[] s_temples =
        ["ruin_words.temple_1", "ruin_words.temple_2", "ruin_words.temple_3", "ruin_words.temple_4"];

    private readonly IWorldTerrainView _terrain = terrain;

    protected override bool TryFind(out int tileX, out int tileY) =>
        NearbyCaption.TryFind(_terrain, StructureKind.RunedStone, out tileX, out tileY);

    protected override string? WordsAt(int tileX, int tileY) =>
        _terrain.ChunkWorld.Generator is IPlaceWorld places && KeyAt(places, _terrain.WorldSeed, tileX, tileY) is { } key
            ? GameText.Current.Text(key)
            : null;

    /// <summary>Gets the key of the writing on the tile, or <see langword="null"/> when no ruin's stone stands there.</summary>
    internal static string? KeyAt(IPlaceWorld places, ulong seed, int tileX, int tileY)
    {
        foreach (PlaceSites sites in places.Places)
        {
            if (sites is not UnderworldYardSites)
            {
                continue;
            }

            foreach ((int cellX, int cellY) in sites.Grid.CellsOver(GridRect.At(tileX, tileY).Grown(sites.Reach)))
            {
                PlaceSite site = sites.GetCell(cellX, cellY);
                if (sites.Covers(in site, tileX, tileY))
                {
                    string[] writings = sites.Kind == PlaceKind.LeftHome ? s_homes
                        : sites.Kind == PlaceKind.MinersCamp ? s_camps
                        : s_temples;
                    return writings[(int)(SpatialHash.Hash(seed, site.TileX, site.TileY) % Writings)];
                }
            }
        }

        return null;
    }
}

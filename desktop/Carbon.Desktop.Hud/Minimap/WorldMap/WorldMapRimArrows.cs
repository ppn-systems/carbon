// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Abstractions.World.Parties;
using Carbon.Desktop.Abstractions.World.Quests;
using Carbon.Desktop.Hud.Minimap.Pins;
using Carbon.Desktop.Hud.Party;
using Carbon.Desktop.Hud.Quests;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Hud.Minimap.WorldMap;

/// <summary>
/// The arrows on the rim of the plot for what one looks for beyond it: the hero, the party, the pin or death mark one is led
/// to and the quest's goal. Nothing else has one, and nothing a filter hides.
/// </summary>
internal static class WorldMapRimArrows
{
    /// <summary>The length from the middle of an arrow to its tip; the hero's is the larger.</summary>
    public const float Size = 10f;

    private const float Inset = 16f;
    private const float HeroHalf = 12f;

    /// <summary>Adds to <paramref name="list"/> the arrows of everything looked for that the plot does not hold.</summary>
    public static void Add(MapMarkList list, in MapSources from, in WorldMapView view, in WorldMapPlot plot)
    {
        ArgumentNullException.ThrowIfNull(list);
        float tileSize = MathF.Max(1f, from.World.ChunkWorld.TileSize);
        AddHero(list, from.World, tileSize, in view, in plot);
        AddGuided(list, in from, in view, in plot);
        if (from.World.Quests.TryGetMarker(out QuestMarker quest))
        {
            AddArrow(list, MapMarkRank.Goal, view.Project(quest.TileX + 0.5f, quest.TileY + 0.5f), QuestGoalGlyph.Color, null, in plot);
        }

        for (int i = 0; from.Party is { } group && i < group.Members.Count; i++)
        {
            if (PartyMapMarkers.IsOnMap(group, i))
            {
                PartyMemberView member = group.Members[i];
                Vector2 at = view.ProjectWorld(new Vector2(member.X, member.Y), tileSize);
                AddArrow(list, MapMarkRank.Party, at, PartyMapMarkers.Color, member.Name, in plot);
            }
        }
    }

    private static void AddHero(MapMarkList list, IWorldReadModel world, float tileSize, in WorldMapView view, in WorldMapPlot plot)
    {
        Vector2 at = view.ProjectWorld(world.LocalPlayerInterpolatedPosition, tileSize);
        if (!plot.Contains(at, WorldMapMarkCollector.HeroMargin))
        {
            Vector2 rim = WorldMapRim.Clamp(in plot, at, Inset);
            list.Add(new MapMark(MapMarkKind.HeroRim, MapMarkRank.Hero, rim, new Vector2(HeroHalf)) { Direction = at - rim });
        }
    }

    private static void AddGuided(MapMarkList list, in MapSources from, in WorldMapView view, in WorldMapPlot plot)
    {
        if (!from.State.ShowPins)
        {
            return;
        }

        if (from.Way.ActivePinId != 0 && from.Pins.Find(from.Way.ActivePinId) is { } pin)
        {
            AddArrow(list, MapMarkRank.Chosen, view.Project(pin.TileX, pin.TileY), MapPinGlyphs.GetPinColor(pin.Icon), null, in plot);
        }

        if (from.Way.IsTrackingDeath && from.Way.LastDeathTile is (float x, float y))
        {
            AddArrow(list, MapMarkRank.Chosen, view.Project(x, y), MapPinGlyphs.GetPinColor(MapPinIconKind.Danger), null, in plot);
        }
    }

    private static void AddArrow(MapMarkList list, MapMarkRank rank, Vector2 at, ColorRgba color, string? name, in WorldMapPlot plot)
    {
        if (plot.Contains(at, WorldMapMarkCollector.MarkMargin))
        {
            return;
        }

        Vector2 rim = WorldMapRim.Clamp(in plot, at, Inset);
        list.Add(new MapMark(MapMarkKind.Rim, rank, rim, new Vector2(Size))
        {
            Direction = at - rim,
            Tint = color,
            Name = name,
            NameColor = color,
            NameScale = UiMetrics.CaptionScale,
        });
    }
}

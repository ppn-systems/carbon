// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Numerics;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Abstractions.World.Parties;
using Carbon.Desktop.Abstractions.World.Quests;
using Carbon.Desktop.Hud.Bosses;
using Carbon.Desktop.Hud.Minimap.Pins;
using Carbon.Desktop.Hud.Party;
using Carbon.Desktop.Hud.Quests;
using Carbon.Desktop.Hud.Treasure;
using Carbon.Desktop.Hud.Villages;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Hud.Minimap.WorldMap;

/// <summary>Gathers the marks of the World Map, each with its rank, its box and its name.</summary>
internal sealed class WorldMapMarkCollector
{
    // Village and shrine names show from this zoom on (about 400 tiles across a 480-pixel map), a cave's from the pins'.
    private const float PlaceNameMinPixelsPerTile = 0.6f;
    private const float PinNameMinPixelsPerTile = 1.2f;

    // How far inside the plot a place has to lie for its sign to be drawn.
    internal const float PlaceMargin = 10f;

    private const int CaveServed = 0;
    private const int ShrineServed = 1;
    private const int VillageServed = 2;

    // How far inside the plot the hero, and any other mark of one point, has to lie to be drawn where it is.
    internal const float HeroMargin = 4f;
    internal const float MarkMargin = 8f;

    private const float HeroHalf = 12f;

    private readonly BalloonLocator _balloon = new();
    private readonly QuestMarkText _questText = new();

    /// <summary>Fills <paramref name="list"/>, the most important first, and orders it.</summary>
    public void Collect(MapMarkList list, in MapSources from, in WorldMapView view, in WorldMapPlot plot)
    {
        ArgumentNullException.ThrowIfNull(list);
        list.Clear();
        AddHero(list, from.World, in view, in plot);
        AddPins(list, in from, in view, in plot);
        this.AddGoals(list, in from, in view, in plot);
        AddBoss(list, from.World, in view, in plot);
        AddParty(list, in from, in view, in plot);
        this.AddPlaces(list, in from, in view, in plot);
        WorldMapActorMarks.Add(list, in from, in view, in plot);
        list.Order();
    }

    private static void AddHero(MapMarkList list, IWorldReadModel world, in WorldMapView view, in WorldMapPlot plot)
    {
        Vector2 at = view.ProjectWorld(world.LocalPlayerInterpolatedPosition, MathF.Max(1f, world.ChunkWorld.TileSize));
        if (plot.Contains(at, HeroMargin))
        {
            list.Add(new MapMark(MapMarkKind.Hero, MapMarkRank.Hero, at, new Vector2(HeroHalf)) { Direction = world.Pose.Facing });
        }
        else
        {
            WorldMapRimArrows.Add(list, new MapMark(MapMarkKind.HeroRim, MapMarkRank.Hero, at, new Vector2(HeroHalf)), in plot);
        }
    }

    // What one looks for and the plot does not hold, as the arrow class takes it.
    private static void AddBeyond(MapMarkList list, MapMarkRank rank, Vector2 at, ColorRgba color, string? name, in WorldMapPlot plot) =>
        WorldMapRimArrows.Add(
            list,
            new MapMark(MapMarkKind.Rim, rank, at, new Vector2(WorldMapRimArrows.Size))
            {
                Tint = color,
                Name = name,
                NameColor = color,
                NameScale = UiMetrics.CaptionScale,
            },
            in plot);

    private static void AddPins(MapMarkList list, in MapSources from, in WorldMapView view, in WorldMapPlot plot)
    {
        if (!from.State.ShowPins)
        {
            return;
        }

        ReadOnlyCollection<MapPinEntry> all = from.Pins.All;
        for (int i = 0; i < all.Count; i++)
        {
            MapPinEntry pin = all[i];
            Vector2 at = view.Project(pin.TileX, pin.TileY);
            bool route = pin.Id == from.Way.ActivePinId;
            if (!plot.Contains(at, MarkMargin))
            {
                if (route)
                {
                    AddBeyond(list, MapMarkRank.Chosen, at, MapPinGlyphs.GetPinColor(pin.Icon), null, in plot);
                }

                continue;
            }

            bool chosen = pin.Id == from.State.SelectedPinId;
            float half = route || chosen ? 13f : 9f;
            list.Add(new MapMark(MapMarkKind.Pin, route || chosen ? MapMarkRank.Chosen : MapMarkRank.Pin, at, new Vector2(half))
            {
                Variant = (byte)pin.Icon,
                IsRoute = route,
                IsChosen = chosen,
                Name = view.PixelsPerTile >= PinNameMinPixelsPerTile || route || chosen ? pin.Name : null,
                NameColor = UiPalette.TextPrimary,
                NameScale = UiMetrics.CaptionScale,
            });
        }

        if (from.Way.LastDeathTile is (float x, float y))
        {
            Vector2 at = view.Project(x, y);
            if (plot.Contains(at, MarkMargin))
            {
                list.Add(new MapMark(MapMarkKind.Death, from.Way.IsTrackingDeath ? MapMarkRank.Chosen : MapMarkRank.Pin, at, new Vector2(from.Way.IsTrackingDeath ? 10f : 7f))
                {
                    IsRoute = from.Way.IsTrackingDeath,
                });
            }
            else if (from.Way.IsTrackingDeath)
            {
                AddBeyond(list, MapMarkRank.Chosen, at, MapPinGlyphs.GetPinColor(MapPinIconKind.Danger), null, in plot);
            }
        }
    }

    private void AddGoals(MapMarkList list, in MapSources from, in WorldMapView view, in WorldMapPlot plot)
    {
        for (int i = 0; i < from.Pings.Count; i++)
        {
            PartyPingView ping = from.Pings[i];
            Vector2 at = view.Project(ping.TileX + 0.5f, ping.TileY + 0.5f);
            if (plot.Contains(at, MarkMargin))
            {
                list.Add(new MapMark(MapMarkKind.Ping, MapMarkRank.Goal, at, new Vector2(10f))
                {
                    Variant = (byte)ping.Kind,
                    Name = ping.SenderName,
                    NameColor = PartyPingMarkers.ColorOf(ping.Kind),
                    NameScale = UiMetrics.CaptionScale,
                });
            }
        }

        if (from.World.Quests.TryGetMarker(out QuestMarker quest))
        {
            Vector2 at = view.Project(quest.TileX + 0.5f, quest.TileY + 0.5f);
            if (plot.Contains(at, MarkMargin))
            {
                list.Add(new MapMark(MapMarkKind.Quest, MapMarkRank.Goal, at, new Vector2(9f))
                {
                    Name = _questText.Describe(in quest, KnownVillages.NameNear(from.Chunks.Landmarks, from.World.WorldSeed, quest.TileX, quest.TileY)),
                    NameColor = QuestGoalGlyph.Color,
                    NameScale = UiMetrics.CaptionScale,
                });
            }
            else
            {
                AddBeyond(list, MapMarkRank.Goal, at, QuestGoalGlyph.Color, null, in plot);
            }
        }

        if (from.World.Treasure.View is { IsHunting: true } hunt)
        {
            Vector2 top = view.Project(hunt.CentreX + 0.5f, hunt.CentreY + 0.5f - hunt.RadiusTiles);
            if (plot.Contains(top, 4f))
            {
                list.Add(new MapMark(MapMarkKind.Label, MapMarkRank.Goal, top, Vector2.Zero)
                {
                    Name = GameText.Get("treasure.map_label"),
                    NameColor = TreasureCircle.Color,
                    NameScale = UiMetrics.CaptionScale,
                });
            }
        }
    }

    private static void AddBoss(MapMarkList list, IWorldReadModel world, in WorldMapView view, in WorldMapPlot plot)
    {
        if (world.WorldBoss.View is { IsOnMap: true } boss)
        {
            Vector2 at = view.ProjectWorld(boss.Position, MathF.Max(1f, world.ChunkWorld.TileSize));
            if (plot.Contains(at, MarkMargin))
            {
                list.Add(new MapMark(MapMarkKind.Boss, MapMarkRank.Boss, at, new Vector2(12f))
                {
                    Name = GameText.Get(boss.NameKey),
                    NameColor = WorldBossMarker.Color,
                    NameScale = UiMetrics.BodyScale,
                });
            }
        }
    }

    private static void AddParty(MapMarkList list, in MapSources from, in WorldMapView view, in WorldMapPlot plot)
    {
        for (int i = 0; from.Party is { } group && i < group.Members.Count; i++)
        {
            if (!PartyMapMarkers.IsOnMap(group, i))
            {
                continue;
            }

            PartyMemberView member = group.Members[i];
            Vector2 at = view.ProjectWorld(new Vector2(member.X, member.Y), MathF.Max(1f, from.World.ChunkWorld.TileSize));
            if (plot.Contains(at, MarkMargin))
            {
                list.Add(new MapMark(MapMarkKind.Party, MapMarkRank.Party, at, PartyMapMarkers.HalfSize(PartyMapMarkers.Cell))
                {
                    Name = member.Name,
                    NameColor = PartyMapMarkers.Color,
                    NameScale = UiMetrics.CaptionScale,
                });
            }
            else
            {
                AddBeyond(list, MapMarkRank.Party, at, PartyMapMarkers.Color, member.Name, in plot);
            }
        }
    }

    private void AddPlaces(MapMarkList list, in MapSources from, in WorldMapView view, in WorldMapPlot plot)
    {
        if (!from.State.ShowLandmarks)
        {
            return;
        }

        OwnPlaceMarks.Add(list, from.World, view.PixelsPerTile, PlaceNameMinPixelsPerTile, in view, in plot);

        // A list serves the last added of a rank first: caves go in first, villages last.
        for (int served = CaveServed; served <= VillageServed; served++)
        {
            AddPlacesServed(list, from.Chunks.Landmarks, from.World.WorldSeed, served, in view, in plot);
        }

        if (_balloon.Find(from.World.ChunkWorld) is (int x, int y))
        {
            Vector2 at = view.Project(x + 0.5f, y + 0.5f);
            if (plot.Contains(at, PlaceMargin))
            {
                list.Add(new MapMark(MapMarkKind.Airship, MapMarkRank.Village, at, LandmarkGlyphs.AirshipHalfSize(LandmarkGlyphs.WorldMapCell)));
            }
        }
    }

    private static void AddPlacesServed(
        MapMarkList list, IReadOnlyList<MapLandmark> places, ulong worldSeed, int served, in WorldMapView view, in WorldMapPlot plot)
    {
        for (int i = 0; i < places.Count; i++)
        {
            MapLandmark place = places[i];
            Vector2 at = view.Project(place.TileX + 0.5f, place.TileY + 0.5f);
            if (ServedAs(place.Type) != served || !plot.Contains(at, PlaceMargin))
            {
                continue;
            }

            float namedFrom = served == CaveServed ? PinNameMinPixelsPerTile : PlaceNameMinPixelsPerTile;
            list.Add(new MapMark(KindOf(place.Type), MapMarkRank.Village, at, LandmarkGlyphs.HalfSize(place.Type, LandmarkGlyphs.WorldMapCell))
            {
                Variant = (byte)place.Type,
                Name = view.PixelsPerTile >= namedFrom ? WorldMapLandmarkNames.Name(in place, worldSeed) : null,
                NameColor = UiPalette.TextWarm,
                NameScale = UiMetrics.CaptionScale,
            });
        }
    }

    // Who gets room for a name first among places: the village, then the shrine, then the cave.
    private static int ServedAs(MapLandmarkKind type)
    {
        if (type.IsVillage())
        {
            return VillageServed;
        }

        return type == MapLandmarkKind.MountainShrine ? ShrineServed : CaveServed;
    }

    private static MapMarkKind KindOf(MapLandmarkKind type)
    {
        if (type.IsVillage())
        {
            return MapMarkKind.Village;
        }

        if (type == MapLandmarkKind.MountainShrine)
        {
            return MapMarkKind.Shrine;
        }

        if (type == MapLandmarkKind.Balloon)
        {
            return MapMarkKind.Airship;
        }

        if (type == MapLandmarkKind.Motherlode)
        {
            return MapMarkKind.Motherlode;
        }

        if (type == MapLandmarkKind.Lighthouse)
        {
            return MapMarkKind.Lighthouse;
        }

        if (type == MapLandmarkKind.Inn)
        {
            return MapMarkKind.Inn;
        }

        if (type == MapLandmarkKind.HotSpring)
        {
            return MapMarkKind.HotSpring;
        }

        if (type == MapLandmarkKind.Shipwreck)
        {
            return MapMarkKind.Shipwreck;
        }

        if (type == MapLandmarkKind.SunkenTemple)
        {
            return MapMarkKind.SunkenTemple;
        }

        if (type is MapLandmarkKind.OutpostHeld or MapLandmarkKind.OutpostFreed)
        {
            return type == MapLandmarkKind.OutpostHeld ? MapMarkKind.OutpostHeld : MapMarkKind.OutpostFreed;
        }

        return type == MapLandmarkKind.CaveExit ? MapMarkKind.CaveExit : MapMarkKind.CaveEntrance;
    }
}

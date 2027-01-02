// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.App.Abstractions.World.Activities;
using Carbon.App.Abstractions.World.Activities.Runs;
using Carbon.App.Hud.Activities.Bosses;
using Carbon.App.Hud.Activities.Treasure;
using Carbon.App.Hud.Minimap.Markers;
using Carbon.App.Hud.Minimap.Pins;
using Carbon.App.Hud.Minimap.WorldMap.Marks;
using Carbon.App.Hud.Social.Party;
using Carbon.App.Ui.Skin.Elements;
using Carbon.Contracts.Social.Parties;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.App.Hud.Minimap.WorldMap.Painters;

/// <summary>Draws the gathered marks, the lowest rank first, over the areas of the hunt and the quest.</summary>
internal static class WorldMapMarkPainter
{
    private const float RimArrowSize = 12f;

    /// <summary>Draws the circles that stand for places of no single point.</summary>
    public static void DrawAreas(GeometryBatch batch, IQuestSession quests, ITreasureSession treasure, in WorldMapView view, in WorldMapPlot plot)
    {
        RectangleF area = plot.Area;
        if (treasure.View is { IsHunting: true } hunt)
        {
            TreasureCircle.Draw(batch, view.Project(hunt.CentreX + 0.5f, hunt.CentreY + 0.5f), hunt.RadiusTiles * view.PixelsPerTile, in area);
        }

        if (quests.TryGetMarker(out QuestMarker quest) && quest.Kind == QuestMarkerKind.Area)
        {
            QuestGoalGlyph.DrawArea(batch, view.Project(quest.TileX + 0.5f, quest.TileY + 0.5f), QuestMarker.AreaRadiusTiles * view.PixelsPerTile, in area);
        }
    }

    /// <summary>Draws <paramref name="marks"/>; <paramref name="sinceOpened"/> is the map's age in seconds.</summary>
    public static void Draw(GeometryBatch batch, ReadOnlySpan<MapMark> marks, in MapLook look, float sinceOpened)
    {
        for (int i = 0; i < marks.Length; i++)
        {
            Draw(batch, in marks[i], in look, sinceOpened);
        }
    }

    private static void Draw(GeometryBatch batch, in MapMark mark, in MapLook look, float sinceOpened)
    {
        Vector2 at = mark.Position;
        switch (mark.Kind)
        {
            case MapMarkKind.Actor:
                ActorGlyphs.DrawActorMarker(batch, (MinimapIconKind)mark.Variant, at, scale: 1.32f);
                break;
            case MapMarkKind.Pin:
                MapPinGlyphs.DrawPin(batch, at, (MapPinIconKind)mark.Variant, 7.2f, mark.IsRoute, mark.IsChosen);
                break;
            case MapMarkKind.Death:
                if (mark.IsRoute)
                {
                    batch.DrawCircle(at, 9f, new ColorRgba(248, 82, 82, 220), 14, 1.4f);
                }

                MapPinGlyphs.DrawDeathMarker(batch, at, 5.5f);
                break;
            case MapMarkKind.Waystone:
                LandmarkGlyphs.DrawWaystone(batch, at, LandmarkGlyphs.WorldMapCell);
                break;
            case MapMarkKind.HomeBed:
                LandmarkGlyphs.DrawHomeBed(batch, at, LandmarkGlyphs.WorldMapCell);
                break;
            case MapMarkKind.Airship:
                // The town's balloon is gathered with no place behind it.
                LandmarkGlyphs.Draw(batch, at, MapLandmarkKind.Balloon, LandmarkGlyphs.WorldMapCell);
                break;
            case MapMarkKind.Party:
                PartyMapMarkers.Draw(batch, at);
                break;
            case MapMarkKind.Boss:
                WorldBossMarker.Draw(batch, at, 7f, 0f);
                break;
            case MapMarkKind.Quest:
                QuestGoalGlyph.Draw(batch, at, 8f);
                break;
            case MapMarkKind.Ping:
                PartyPingMarkers.Draw(batch, at, 8f, (PartyPingKind)mark.Variant);
                break;
            case MapMarkKind.Hero:
                HeroRing.Draw(batch, at, in look);
                HeroRing.DrawClosing(batch, at, sinceOpened, look.Still);
                HeroMark.Draw(batch, at, mark.Direction, HeroMark.WorldMapSize);
                break;
            case MapMarkKind.HeroRim:
                MapPinGlyphs.DrawDirectionArrow(batch, at, mark.Direction, RimArrowSize, HeroMark.Ember);
                break;
            case MapMarkKind.Rim:
                MapPinGlyphs.DrawDirectionArrow(batch, at, mark.Direction, WorldMapRimArrows.Size, mark.Tint);
                break;
            case MapMarkKind.Label:
                break;
            case MapMarkKind.Village:
            case MapMarkKind.Shrine:
            case MapMarkKind.CaveEntrance:
            case MapMarkKind.CaveExit:
            case MapMarkKind.DeepShaft:
            case MapMarkKind.DeepAscent:
            case MapMarkKind.LeftHome:
            case MapMarkKind.MinersCamp:
            case MapMarkKind.RootTemple:
            case MapMarkKind.GreatTemple:
            case MapMarkKind.Motherlode:
            case MapMarkKind.OutpostHeld:
            case MapMarkKind.OutpostFreed:
            case MapMarkKind.Inn:
            case MapMarkKind.Lighthouse:
            case MapMarkKind.HotSpring:
            case MapMarkKind.Shipwreck:
            case MapMarkKind.SunkenTemple:
            case MapMarkKind.KeeperLair:
            default:
                // Every other mark is a place's, whose kind is the mark's variant.
                LandmarkGlyphs.Draw(batch, at, (MapLandmarkKind)mark.Variant, LandmarkGlyphs.WorldMapCell);
                break;
        }
    }
}

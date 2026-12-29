// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Hud.Minimap.Pins;

/// <summary>The marks of the creatures and people on a map.</summary>
internal static class ActorGlyphs
{
    private static readonly ColorRgba s_outline = new(12, 16, 24, 248);
    private static readonly ColorRgba s_bossColor = new(244, 63, 94, 255);
    private static readonly ColorRgba s_bossRim = new(250, 204, 21, 255);
    private static readonly ColorRgba s_eliteColor = new(249, 115, 22, 255);
    private static readonly ColorRgba s_otherPlayerColor = new(56, 189, 248, 255);
    private static readonly ColorRgba s_monsterColor = new(239, 68, 68, 255);
    private static readonly ColorRgba s_npcColor = new(250, 204, 21, 255);
    private static readonly ColorRgba s_wandererColor = new(232, 121, 249, 255);
    private static readonly ColorRgba s_traderColor = new(252, 211, 77, 255);
    private static readonly ColorRgba s_smithColor = new(148, 163, 184, 255);

    /// <summary>Draws a trader marker: a gold coin.</summary>
    public static void DrawTraderMarker(GeometryBatch batch, Vector2 center, float radius)
    {
        batch.FillCircle(center, radius + 1.1f, s_outline, 12);
        batch.FillCircle(center, radius, s_traderColor, 12);
        batch.DrawCircle(center, radius * 0.55f, s_outline, 10, 1f);
    }

    /// <summary>Draws a blacksmith marker: a grey anvil block.</summary>
    public static void DrawSmithMarker(GeometryBatch batch, Vector2 center, float radius)
    {
        RectangleF outer = new(center.X - radius - 1.1f, center.Y - (radius * 0.55f) - 1.1f, (radius * 2f) + 2.2f, (radius * 1.1f) + 2.2f);
        batch.FillRectangle(in outer, s_outline);
        RectangleF top = new(center.X - radius, center.Y - (radius * 0.55f), radius * 2f, radius * 0.5f);
        batch.FillRectangle(in top, s_smithColor);
        RectangleF foot = new(center.X - (radius * 0.45f), center.Y - (radius * 0.05f), radius * 0.9f, radius * 0.6f);
        batch.FillRectangle(in foot, s_smithColor);
    }

    /// <summary>Draws an Elite monster marker (orange with bright rim).</summary>
    public static void DrawEliteMarker(GeometryBatch batch, Vector2 center, float radius)
    {
        batch.FillCircle(center, radius + 1.2f, s_outline, 10);
        batch.FillCircle(center, radius + 0.5f, s_bossRim, 10);
        batch.FillCircle(center, MathF.Max(1.8f, radius - 0.5f), s_eliteColor, 10);
    }

    /// <summary>Draws a Boss monster marker (larger crimson diamond + gold crown halo).</summary>
    public static void DrawBossMarker(GeometryBatch batch, Vector2 center, float radius)
    {
        batch.DrawCircle(center, radius + 2.2f, s_bossRim, 12, 1.3f);
        GlyphShapes.Diamond(batch, center, radius, radius, s_bossColor, s_outline);
        batch.FillCircle(center, MathF.Max(1.5f, radius * 0.32f), s_bossRim, 8);
    }

    /// <summary>Draws a replicated actor marker shared between the Minimap and expanded World Map.</summary>
    public static void DrawActorMarker(GeometryBatch batch, MinimapIconKind kind, Vector2 position, float scale = 1f)
    {
        switch (kind)
        {
            case MinimapIconKind.Shrine:
                LandmarkGlyphs.DrawShrine(batch, position, MathF.Round(scale));
                break;
            case MinimapIconKind.Trader:
                DrawTraderMarker(batch, position, 2.6f * scale);
                break;
            case MinimapIconKind.WanderingTrader:
                batch.FillCircle(position, 4.4f * scale, s_outline, 12);
                batch.FillCircle(position, 3.4f * scale, s_wandererColor, 12);
                DrawTraderMarker(batch, position, 1.8f * scale);
                break;
            case MinimapIconKind.Blacksmith:
                DrawSmithMarker(batch, position, 2.8f * scale);
                break;
            case MinimapIconKind.Npc:
                batch.FillCircle(position, 2.2f * scale, s_npcColor, 8);
                break;
            case MinimapIconKind.Village:
                LandmarkGlyphs.DrawVillage(batch, position, MapLandmarkKind.RiverVillage, MathF.Round(scale));
                break;
            case MinimapIconKind.Player:
                batch.FillCircle(position, 3.2f * scale, s_outline, 10);
                batch.FillCircle(position, 2.4f * scale, s_otherPlayerColor, 10);
                break;
            case MinimapIconKind.MonsterBoss:
                DrawBossMarker(batch, position, 4.5f * scale);
                break;
            case MinimapIconKind.MonsterElite:
                DrawEliteMarker(batch, position, 3.3f * scale);
                break;
            case MinimapIconKind.CaveEntrance:
                LandmarkGlyphs.DrawCaveEntrance(batch, position, MathF.Round(scale));
                break;
            case MinimapIconKind.CaveExit:
                LandmarkGlyphs.DrawCaveExit(batch, position, MathF.Round(scale));
                break;
            case MinimapIconKind.Airship:
                LandmarkGlyphs.DrawAirship(batch, position, MathF.Round(scale));
                break;
            case MinimapIconKind.Motherlode:
                LandmarkGlyphs.DrawMotherlode(batch, position, MathF.Round(scale));
                break;
            case MinimapIconKind.OutpostHeld:
                LandmarkGlyphs.DrawOutpostHeld(batch, position, MathF.Round(scale));
                break;
            case MinimapIconKind.OutpostFreed:
                LandmarkGlyphs.DrawOutpostFreed(batch, position, MathF.Round(scale));
                break;
            case MinimapIconKind.Inn:
                LandmarkGlyphs.DrawInn(batch, position, MathF.Round(scale));
                break;
            case MinimapIconKind.Lighthouse:
                LandmarkGlyphs.DrawLighthouse(batch, position, MathF.Round(scale));
                break;
            case MinimapIconKind.HotSpring:
                LandmarkGlyphs.DrawHotSpring(batch, position, MathF.Round(scale));
                break;
            case MinimapIconKind.Shipwreck:
                LandmarkGlyphs.DrawShipwreck(batch, position, MathF.Round(scale));
                break;
            case MinimapIconKind.SunkenTemple:
                LandmarkGlyphs.DrawSunkenTemple(batch, position, MathF.Round(scale));
                break;
            case MinimapIconKind.Monster:
            default:
                batch.FillCircle(position, 2.8f * scale, s_outline, 8);
                batch.FillCircle(position, 2.1f * scale, s_monsterColor, 8);
                break;
        }
    }
}

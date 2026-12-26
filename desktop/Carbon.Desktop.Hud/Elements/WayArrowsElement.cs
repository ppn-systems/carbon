// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Abstractions.World.Parties;
using Carbon.Desktop.Abstractions.World.Quests;
using Carbon.Desktop.Hud.Common;
using Carbon.Desktop.Hud.Minimap;
using Carbon.Desktop.Hud.Minimap.Pins;
using Carbon.Desktop.Hud.Party;
using Carbon.Desktop.Hud.Quests;
using Carbon.Desktop.Hud.Villages;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Hud.Elements;

/// <summary>The arrows at the screen edge that point at the quest mark and at party pings, with their distance (ADR-122).</summary>
internal sealed class WayArrowsElement(HudSurface surface, KnownVillages? villages = null) : HudElementView
{
    /// <summary>A mark nearer than this is on screen: no arrow, in tiles.</summary>
    internal const float HideWithinTiles = 12f;

    private readonly QuestMarkText _questText = new();

    internal override void DrawGeometry(in HudFrame f)
    {
        if (TryAimQuest(in f, out _, out Vector2 at, out Vector2 towards, out _))
        {
            MapPinGlyphs.DrawDirectionArrow(f.Geometry, at, towards, 11f, QuestGoalGlyph.Color);
        }

        IReadOnlyList<PartyPingView> pings = surface.State.Pings;
        for (int i = 0; i < pings.Count; i++)
        {
            if (TryAim(in f, pings[i].TileX, pings[i].TileY, HideWithinTiles, out at, out towards, out _))
            {
                MapPinGlyphs.DrawDirectionArrow(f.Geometry, at, towards, 11f, PartyPingMarkers.ColorOf(pings[i].Kind));
                PartyPingMarkers.Draw(f.Geometry, at - (towards / towards.Length() * 22f), 6f, pings[i].Kind);
            }
        }
    }

    internal override void DrawText(SpriteBatch spriteBatch, in HudFrame f)
    {
        if (TryAimQuest(in f, out QuestMarker marker, out Vector2 at, out _, out int tiles))
        {
            DrawLabel(spriteBatch, f.Font, _questText.Describe(in marker, villages?.NameNear(marker.TileX, marker.TileY)), tiles, at, QuestGoalGlyph.Color);
        }

        IReadOnlyList<PartyPingView> pings = surface.State.Pings;
        for (int i = 0; i < pings.Count; i++)
        {
            if (TryAim(in f, pings[i].TileX, pings[i].TileY, HideWithinTiles, out at, out _, out tiles))
            {
                DrawLabel(spriteBatch, f.Font, pings[i].SenderName, tiles, at, PartyPingMarkers.ColorOf(pings[i].Kind));
            }
        }
    }

    private static bool TryAimQuest(in HudFrame f, out QuestMarker marker, out Vector2 at, out Vector2 towards, out int tiles)
    {
        marker = default;
        at = default;
        towards = default;
        tiles = 0;
        if (!f.World.Quests.TryGetMarker(out marker))
        {
            return false;
        }

        float hideWithin = marker.Kind == QuestMarkerKind.Area ? QuestMarker.AreaRadiusTiles : HideWithinTiles;
        return TryAim(in f, marker.TileX, marker.TileY, hideWithin, out at, out towards, out tiles);
    }

    private static bool TryAim(in HudFrame f, int tileX, int tileY, float hideWithin, out Vector2 at, out Vector2 towards, out int tiles)
    {
        IWorldReadModel world = f.World;
        Vector2 player = world.LocalPlayerInterpolatedPosition / MathF.Max(1f, world.ChunkWorld.TileSize);
        towards = new Vector2(tileX + 0.5f, tileY + 0.5f) - player;
        float distance = towards.Length();
        tiles = (int)MathF.Round(distance);
        at = default;
        if (distance <= hideWithin)
        {
            return false;
        }

        Vector2 origin = f.PlayerCanvasPos ?? new Vector2(f.ViewportWidth * 0.5f, f.ViewportHeight * 0.5f);
        at = EdgeArrow.Place(origin, towards, f.ViewportWidth, f.ViewportHeight);
        return true;
    }

    // The name above the distance, under the arrow.
    private static void DrawLabel(SpriteBatch spriteBatch, BitmapFont font, string name, int tiles, Vector2 at, Carbon.Graphics.Batching.Common.ColorRgba color)
    {
        float half = font.MeasureString(name, Carbon.Graphics.Fonts.Layout.TextLayoutOptions.Default, UiMetrics.CaptionScale).Width / 2f;
        spriteBatch.DrawOutlinedString(font, name, new Vector2(at.X - half, at.Y + 14f), color, UiPalette.TextOutline, 1, UiMetrics.CaptionScale);
        Span<char> buffer = stackalloc char[32];
        ReadOnlySpan<char> distance = MinimapNavigationBanner.FormatDistance(tiles, GameText.Get("world_map.distance_unit"), buffer);
        spriteBatch.DrawOutlinedString(font, distance, new Vector2(at.X - half, at.Y + 28f), UiPalette.TextPrimary, UiPalette.TextOutline, 1, UiMetrics.CaptionScale);
    }
}

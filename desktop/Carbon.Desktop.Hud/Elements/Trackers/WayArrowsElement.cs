// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World.Activities.Runs;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Abstractions.World.Social;
using Carbon.Desktop.Hud.Activities.Quests.Presentation;
using Carbon.Desktop.Hud.Common.Labels;
using Carbon.Desktop.Hud.Minimap;
using Carbon.Desktop.Hud.Minimap.Markers;
using Carbon.Desktop.Hud.Minimap.Pins;
using Carbon.Desktop.Hud.Social.Party;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.Ui.Skin.Elements;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Hud.Elements.Trackers;

/// <summary>The arrows at the screen edge that point at the quest mark and at party pings, with their distance (ADR-122).</summary>
internal sealed class WayArrowsElement(HudSurface surface, IWorldTerrainView terrain, IQuestSession quests, KnownVillages? villages = null) : HudElementView
{
    /// <summary>A mark nearer than this is on screen: no arrow, in tiles.</summary>
    internal const float HideWithinTiles = 12f;

    private const float LabelBelow = 14f;
    private const float LabelLine = 14f;
    private const float LabelMargin = 4f;

    private readonly QuestMarkText _questText = new();

    internal override void DrawGeometry(in HudFrame f)
    {
        if (this.TryAimQuest(in f, out _, out Vector2 at, out Vector2 towards, out _))
        {
            MapPinGlyphs.DrawDirectionArrow(f.Geometry, at, towards, 11f, QuestGoalGlyph.Color);
        }

        IReadOnlyList<PartyPingView> pings = surface.State.Pings;
        for (int i = 0; i < pings.Count; i++)
        {
            if (this.TryAim(in f, pings[i].TileX, pings[i].TileY, HideWithinTiles, out at, out towards, out _))
            {
                MapPinGlyphs.DrawDirectionArrow(f.Geometry, at, towards, 11f, PartyPingMarkers.ColorOf(pings[i].Kind));
                PartyPingMarkers.Draw(f.Geometry, at - (towards / towards.Length() * 22f), 6f, pings[i].Kind);
            }
        }
    }

    internal override void DrawText(SpriteBatch spriteBatch, in HudFrame f)
    {
        if (this.TryAimQuest(in f, out QuestMarker marker, out Vector2 at, out _, out int tiles))
        {
            DrawLabel(spriteBatch, in f, _questText.Describe(in marker, villages?.NameNear(marker.TileX, marker.TileY)), tiles, at, QuestGoalGlyph.Color);
        }

        IReadOnlyList<PartyPingView> pings = surface.State.Pings;
        for (int i = 0; i < pings.Count; i++)
        {
            if (this.TryAim(in f, pings[i].TileX, pings[i].TileY, HideWithinTiles, out at, out _, out tiles))
            {
                DrawLabel(spriteBatch, in f, pings[i].SenderName, tiles, at, PartyPingMarkers.ColorOf(pings[i].Kind));
            }
        }
    }

    private bool TryAimQuest(in HudFrame f, out QuestMarker marker, out Vector2 at, out Vector2 towards, out int tiles)
    {
        marker = default;
        at = default;
        towards = default;
        tiles = 0;
        if (!quests.TryGetMarker(out marker))
        {
            return false;
        }

        float hideWithin = marker.Kind == QuestMarkerKind.Area ? QuestMarker.AreaRadiusTiles : HideWithinTiles;
        return this.TryAim(in f, marker.TileX, marker.TileY, hideWithin, out at, out towards, out tiles);
    }

    private bool TryAim(in HudFrame f, int tileX, int tileY, float hideWithin, out Vector2 at, out Vector2 towards, out int tiles)
    {
        Vector2 player = terrain.LocalPlayerInterpolatedPosition / MathF.Max(1f, terrain.ChunkWorld.TileSize);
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

    /// <summary>
    /// Gets the left end of both lines under an arrow: centred on it, and moved as far as needed to hold lines of
    /// <paramref name="width"/> inside a screen of the given size.
    /// </summary>
    internal static Vector2 LabelOrigin(Vector2 arrow, float width, int viewportWidth, int viewportHeight) => new(
        Math.Clamp(arrow.X - (width / 2f), LabelMargin, Math.Max(LabelMargin, viewportWidth - width - LabelMargin)),
        Math.Clamp(arrow.Y + LabelBelow, LabelMargin, Math.Max(LabelMargin, viewportHeight - (LabelLine * 2f) - LabelMargin)));

    // The name above the distance, under the arrow.
    private static void DrawLabel(SpriteBatch spriteBatch, in HudFrame f, string name, int tiles, Vector2 at, ColorRgba color)
    {
        Span<char> buffer = stackalloc char[32];
        ReadOnlySpan<char> distance = MinimapNavigationBanner.FormatDistance(tiles, GameText.Get("world_map.distance_unit"), buffer);
        float width = MathF.Max(
            f.Font.MeasureString(name, TextLayoutOptions.Default, UiMetrics.CaptionScale).Width,
            f.Font.MeasureString(distance, TextLayoutOptions.Default, UiMetrics.CaptionScale).Width);
        Vector2 origin = LabelOrigin(at, width, f.ViewportWidth, f.ViewportHeight);
        spriteBatch.DrawOutlinedString(f.Font, name, origin, color, UiPalette.TextOutline, UiMetrics.CaptionScale);
        spriteBatch.DrawOutlinedString(f.Font, distance, origin + new Vector2(0f, LabelLine), UiPalette.TextPrimary, UiPalette.TextOutline, UiMetrics.CaptionScale);
    }
}

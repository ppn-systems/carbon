// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Localization.Text;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Desktop.Hud.Common.Labels;
using Carbon.Desktop.Hud.Minimap.Markers;
using Carbon.Desktop.Hud.Minimap.Pins;
using Carbon.Desktop.Ui.Fonts;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Hud.Minimap;

/// <summary>
/// The banner of the active route beside the minimap, with its compass arrow and the arrow that circles the player. It
/// shows whether or not the minimap does.
/// </summary>
internal sealed class MinimapNavigationBanner
{
    /// <summary>Gets the compact top-right HUD navigation banner sitting immediately left of the minimap or clock.</summary>
    internal static RectangleF GetRect(int viewportWidth, bool showMinimap = true, float minTop = 0f)
    {
        RectangleF anchor = showMinimap
            ? HudColumnLayout.GetMinimapFrameRect(viewportWidth)
            : HudColumnLayout.GetClockRect(viewportWidth, showMinimap: false);
        const float bannerW = 174f;
        const float bannerH = 34f;
        // The mail envelope has the place beside the clock, so the banner stays left of its column.
        RectangleF clock = HudColumnLayout.GetClockRect(viewportWidth, showMinimap);
        float right = Social.Mail.MailIconWidget.Rect(in clock).X - 6f;
        return new RectangleF(MathF.Max(8f, right - bannerW), MathF.Max(anchor.Y, minTop), bannerW, bannerH);
    }

    /// <summary>Gets the close <c>[X]</c> hit rectangle inside <see cref="GetRect"/>.</summary>
    internal static RectangleF GetCloseRect(int viewportWidth, bool showMinimap = true, float minTop = 0f)
    {
        RectangleF banner = GetRect(viewportWidth, showMinimap, minTop);
        return new RectangleF(banner.Right - 22f, banner.Y + 6f, 18f, 22f);
    }

    /// <summary>Draws the active-route banner skin (independent of minimap visibility).</summary>
    public static void DrawSkin(
        SpriteBatch spriteBatch,
        NineSliceUiSkin skin,
        int viewportWidth,
        bool showMinimap,
        WayMarker way,
        float minTop = 0f)
    {
        if (way.TryGetTarget(out MapNavigationTarget activeTarget))
        {
            RectangleF banner = GetRect(viewportWidth, showMinimap, minTop);
            HudPlate.Draw(spriteBatch, skin, in banner, edge: MapPinGlyphs.GetPinColor(activeTarget.Icon));
        }
    }

    /// <summary>Draws the HUD navigation banner compass &amp; player-orbiting guide arrow regardless of minimap toggle.</summary>
    public static void DrawGeometry(
        GeometryBatch batch,
        IWorldTerrainView terrain,
        WayMarker way,
        int viewportWidth,
        bool showMinimap,
        float animTime,
        Vector2? playerCanvasPos,
        float minTop = 0f)
    {
        if (!way.TryGetTarget(out MapNavigationTarget target))
        {
            return;
        }

        float tileSize = MathF.Max(1f, terrain.ChunkWorld.TileSize);
        Vector2 playerTile = terrain.LocalPlayerInterpolatedPosition / tileSize;
        Vector2 deltaTiles = new(target.TileX - playerTile.X, target.TileY - playerTile.Y);
        Vector2 dir = deltaTiles.LengthSquared() > 1e-4f ? Vector2.Normalize(deltaTiles) : new Vector2(0f, -1f);
        ColorRgba pinColor = MapPinGlyphs.GetPinColor(target.Icon);

        RectangleF banner = GetRect(viewportWidth, showMinimap, minTop);
        if (target.OtherWorldId is null)
        {
            MapPinGlyphs.DrawDirectionArrow(batch, new Vector2(banner.X + 16f, banner.Y + (banner.Height * 0.5f)), dir, 7.2f, pinColor);
        }

        RectangleF closeRect = GetCloseRect(viewportWidth, showMinimap, minTop);
        batch.DrawLine(new Vector2(closeRect.X + 5f, closeRect.Y + 6f), new Vector2(closeRect.Right - 5f, closeRect.Bottom - 6f), UiPalette.TextMuted, 1.4f);
        batch.DrawLine(new Vector2(closeRect.Right - 5f, closeRect.Y + 6f), new Vector2(closeRect.X + 5f, closeRect.Bottom - 6f), UiPalette.TextMuted, 1.4f);

        if (target.OtherWorldId is null && playerCanvasPos is Vector2 pCanvas && deltaTiles.LengthSquared() > 25f)
        {
            float orbit = 54f + (2.5f * MathF.Sin(animTime * 4f));
            MapPinGlyphs.DrawDirectionArrow(batch, pCanvas + (dir * orbit), dir, 8f, pinColor with { A = 215 });
        }
    }

    /// <summary>Draws the active route banner label and distance without per-frame heap allocations.</summary>
    public void DrawText(
        SpriteBatch spriteBatch,
        GameFontSet fonts,
        IWorldTerrainView terrain,
        WayMarker way,
        int viewportWidth,
        bool showMinimap,
        float minTop = 0f)
    {
        if (!way.TryGetTarget(out MapNavigationTarget target))
        {
            return;
        }

        ColorRgba outline = UiPalette.TextOutline;
        RectangleF banner = GetRect(viewportWidth, showMinimap, minTop);
        ReadOnlySpan<char> label = target.Label.AsSpan(0, Math.Min(15, target.Label.Length));
        spriteBatch.DrawOutlinedString(fonts.Ui, label, new Vector2(banner.X + 30f, banner.Y + 4f), UiPalette.TextPrimary, outline, 0.78f);

        float tileSize = MathF.Max(1f, terrain.ChunkWorld.TileSize);
        int distTiles = Math.Max(0, (int)MathF.Round(Vector2.Distance(terrain.LocalPlayerInterpolatedPosition / tileSize, new Vector2(target.TileX, target.TileY))));
        Span<char> distBuf = stackalloc char[48];
        ReadOnlySpan<char> distText = this.DescribeRoute(in target, distTiles, distBuf);
        if (!distText.IsEmpty)
        {
            spriteBatch.DrawOutlinedString(fonts.NumericCaption, distText, new Vector2(banner.X + 30f, banner.Y + 18f), MapPinGlyphs.GetPinColor(target.Icon), outline, 1f);
        }
    }

    private readonly CachedText _elsewhere = new();

    /// <summary>Gets the banner's second line: the distance, or the world's name, then any loot countdown.</summary>
    internal ReadOnlySpan<char> DescribeRoute(in MapNavigationTarget target, int distanceTiles, Span<char> buffer)
    {
        ReadOnlySpan<char> place = target.OtherWorldId is { } worldId
            ? _elsewhere.Format("world_map.in_world", new TextArg("world", WorldNames.Get(worldId)))
            : FormatDistance(distanceTiles, GameText.Get("world_map.distance_unit"), buffer);
        if (target.SecondsLeft <= 0)
        {
            return place;
        }

        int length = Math.Min(place.Length, buffer.Length - 2 - DurationTextFormatter.ClockLength);
        place[..length].CopyTo(buffer);
        buffer[length++] = ' ';
        buffer[length++] = ' ';
        return buffer[..(length + DurationTextFormatter.FormatClock(target.SecondsLeft, buffer[length..]))];
    }

    /// <summary>Formats integer distance plus unit suffix into <paramref name="buffer"/> without allocating.</summary>
    internal static ReadOnlySpan<char> FormatDistance(int distanceTiles, string unit, Span<char> buffer)
    {
        int len = GameText.Numbers.Quantity(distanceTiles, buffer);
        if (len == 0)
        {
            return [];
        }

        int pos = len;
        if (pos < buffer.Length)
        {
            buffer[pos++] = ' ';
        }

        ReadOnlySpan<char> unitSpan = unit.AsSpan();
        int copyLen = Math.Min(unitSpan.Length, buffer.Length - pos);
        unitSpan[..copyLen].CopyTo(buffer[pos..]);
        return buffer[..(pos + copyLen)];
    }
}

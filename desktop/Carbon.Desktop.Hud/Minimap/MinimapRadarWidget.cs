// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Numerics;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Abstractions.World.Parties;
using Carbon.Desktop.Abstractions.World.Quests;
using Carbon.Desktop.Hud.Bosses;
using Carbon.Desktop.Hud.Clock;
using Carbon.Desktop.Hud.Common;
using Carbon.Desktop.Hud.Minimap.Pins;
using Carbon.Desktop.Hud.Party;
using Carbon.Desktop.Hud.Quests;
using Carbon.Desktop.Hud.Treasure;
using Carbon.Desktop.Ui.Fonts;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Rendering;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Graphics.OpenGL.Abstractions;
using Carbon.Graphics.OpenGL.Textures;
using Carbon.Maps.Data;
using Carbon.Maps.Streaming;
using Carbon.Primitives.Math;

namespace Carbon.Desktop.Hud.Minimap;

/// <summary>
/// Minimap in the right-hand HUD column (<see cref="HudLayout"/>, under the clock and clear of the status-effect strip).
/// Terrain comes from <see cref="MinimapTerrainCache"/>: one GL atlas texel per tile, a chunk is baked when it first
/// enters the view and re-baked only when the session reports it dirty. Markers come from
/// <see cref="MinimapIconCollector"/> (villages, traders, blacksmiths, players and monsters already in the AoI). The
/// player is a facing arrow at the centre, north is marked on the top edge, and the mouse wheel over the map zooms.
/// Steady-state frames allocate nothing: buffers are reused and text is formatted into stack spans.
/// </summary>
internal sealed class MinimapRadarWidget : IMinimapTextureSink, IDisposable
{
    /// <summary>Chunk bakes allowed per frame, so a teleport spreads its work over a few frames.</summary>
    internal const int MaxBakesPerFrame = 3;

    private const int MaxIcons = 160;
    private const float TwilightHours = 2f;
    private const float NorthBadgeInset = 10f;
    private const int MaskSegments = 12;
    private const float NightDim = 0.3f;
    private const float NightWashAlpha = 0.22f;

    private static readonly ColorRgba s_mapBackground = new(14, 20, 30, 255);
    private static readonly ColorRgba s_mapBorder = new(148, 163, 184, 235);
    private static readonly ColorRgba s_nightWash = new(34, 52, 110, 255);
    private static readonly ColorRgba s_innerShadow = new(0, 0, 0, 70);
    private static readonly ColorRgba s_maskFill = new(UiPalette.CardFill.R, UiPalette.CardFill.G, UiPalette.CardFill.B, 255);
    private static readonly ColorRgba s_playerFill = new(255, 255, 255, 255);
    private static readonly ColorRgba s_arrowOutline = new(15, 23, 42, 255);
    private static readonly ColorRgba s_npc = new(250, 204, 21, 255);
    private static readonly ColorRgba s_target = new(250, 204, 21, 255);
    private static readonly ColorRgba s_northBadge = new(15, 23, 42, 240);

    private readonly MinimapTerrainCache _cache = new();
    private readonly BalloonLocator _balloon = new();
    private readonly MinimapIcon[] _icons = new MinimapIcon[MaxIcons];
    private readonly IGraphicsDevice _device;
    private Texture2D? _atlas;
    private ChunkWorld2D? _boundWorld;
    private IVectorArtLibrary? _boundArt;
    private MinimapView _view;

    /// <summary>Gets or sets the party pings marked on the radar (ADR-122).</summary>
    public IReadOnlyList<PartyPingView> Pings { get; set; } = [];

    /// <summary>Gets or sets the party whose members are marked (ADR-101).</summary>
    public PartyView? Party { get; set; }

    private int _iconCount;
    private int _zoomLevel = MinimapView.DefaultZoomLevel;
    private bool _disposed;

    public MinimapRadarWidget(IGraphicsDevice device) => _device = device ?? throw new ArgumentNullException(nameof(device));

    /// <summary>Re-bakes chunk <c>(chunkX, chunkY)</c> the next time it is visible (terrain changed).</summary>
    public void InvalidateChunk(int chunkX, int chunkY) => _cache.Invalidate(chunkX, chunkY);

    /// <summary>Gets the tile under <paramref name="canvasPos"/> of the radar as last drawn.</summary>
    public (int TileX, int TileY) TileAt(Vector2 canvasPos) =>
        ((int)MathF.Floor(_view.MinTileX + ((canvasPos.X - _view.MapRect.X) / MathF.Max(0.001f, _view.PixelsPerTile))),
         (int)MathF.Floor(_view.MinTileY + ((canvasPos.Y - _view.MapRect.Y) / MathF.Max(0.001f, _view.PixelsPerTile))));

    /// <summary>Returns whether <paramref name="mousePos"/> is over the map.</summary>
    public static bool ContainsPoint(Vector2 mousePos, int viewportWidth, float columnInset = 0f) => HudLayout.GetMinimapMapRect(viewportWidth, columnInset).Contains(mousePos);

    /// <summary>Gets or sets how far the column is pushed down for a notice above the minimap (<see cref="HudLayout.GetMinimapFrameRect"/>).</summary>
    public float ColumnInset { get; set; }

    /// <summary>Zooms in (<paramref name="steps"/> &gt; 0) or out when the cursor is over the map.</summary>
    /// <returns>Whether the map consumed the wheel.</returns>
    public bool TryZoom(Vector2 mousePos, int steps, int viewportWidth)
    {
        if (steps == 0 || !ContainsPoint(mousePos, viewportWidth, this.ColumnInset))
        {
            return false;
        }

        _zoomLevel = Math.Clamp(_zoomLevel - steps, 0, MinimapView.ZoomLevelCount - 1);
        return true;
    }

    /// <inheritdoc/>
    void IMinimapTextureSink.UploadChunk(int slotX, int slotY, ReadOnlySpan<byte> rgba) =>
        _atlas?.SetData(rgba, slotX * Chunk2D.Size, slotY * Chunk2D.Size, Chunk2D.Size, Chunk2D.Size);

    /// <summary>Gets the compact top-right HUD navigation banner sitting immediately left of the minimap or clock.</summary>
    internal static RectangleF GetNavigationBannerRect(int viewportWidth, bool showMinimap = true, float minTop = 0f)
    {
        RectangleF anchor = showMinimap
            ? HudLayout.GetMinimapFrameRect(viewportWidth)
            : HudLayout.GetClockRect(viewportWidth, showMinimap: false);
        const float bannerW = 174f;
        const float bannerH = 34f;
        // The mail envelope has the place beside the clock, so the banner stays left of its column.
        RectangleF clock = HudLayout.GetClockRect(viewportWidth, showMinimap);
        float right = Mail.MailIconWidget.Rect(in clock).X - 6f;
        return new RectangleF(MathF.Max(8f, right - bannerW), MathF.Max(anchor.Y, minTop), bannerW, bannerH);
    }

    /// <summary>Gets the close <c>[X]</c> hit rectangle inside <see cref="GetNavigationBannerRect"/>.</summary>
    internal static RectangleF GetNavigationCloseRect(int viewportWidth, bool showMinimap = true, float minTop = 0f)
    {
        RectangleF banner = GetNavigationBannerRect(viewportWidth, showMinimap, minTop);
        return new RectangleF(banner.Right - 22f, banner.Y + 6f, 18f, 22f);
    }

    /// <summary>Draws the active-route banner skin (independent of minimap visibility).</summary>
    public static void DrawNavigationBannerSkin(
        SpriteBatch spriteBatch,
        NineSliceUiSkin skin,
        int viewportWidth,
        bool showMinimap,
        ExploredMapArchive archive,
        float minTop = 0f)
    {
        if (archive.TryGetActiveTarget(out MapNavigationTarget activeTarget))
        {
            RectangleF banner = GetNavigationBannerRect(viewportWidth, showMinimap, minTop);
            skin.DrawCard(spriteBatch, in banner, MapPinGlyphs.GetPinColor(activeTarget.Icon), bodyAlpha: 230);
        }
    }

    /// <summary>Pass 1: frame, map background and the cached terrain chunks.</summary>
    public void DrawSkin(
        SpriteBatch spriteBatch,
        NineSliceUiSkin skin,
        IWorldTerrainView world,
        IVectorArtLibrary? art,
        int viewportWidth)
    {
        ArgumentNullException.ThrowIfNull(world);
        RectangleF frame = HudLayout.GetMinimapFrameRect(viewportWidth, this.ColumnInset);
        RectangleF map = HudLayout.GetMinimapMapRect(viewportWidth, this.ColumnInset);
        skin.DrawCard(spriteBatch, in frame, UiPalette.BorderOuter, bodyAlpha: 236);
        skin.DrawInset(spriteBatch, in map, s_mapBackground, UiPalette.BorderSubtle);

        ChunkWorld2D chunkWorld = world.ChunkWorld;
        if (!ReferenceEquals(chunkWorld, _boundWorld) || !ReferenceEquals(art, _boundArt))
        {
            _cache.Clear();
            _boundWorld = chunkWorld;
            _boundArt = art;
        }

        _view = MinimapView.Create(world.LocalPlayerInterpolatedPosition, chunkWorld.TileSize, _zoomLevel, map);
        this.EnsureAtlas();
        if (_atlas is null)
        {
            return;
        }

        (int MinX, int MinY, int MaxX, int MaxY) range = _view.VisibleChunks();
        _ = _cache.Prepare(chunkWorld, art, range, this, MaxBakesPerFrame);

        float minTx = _view.MinTileX;
        float minTy = _view.MinTileY;
        float maxTx = minTx + (_view.RadiusTiles * 2f);
        float maxTy = minTy + (_view.RadiusTiles * 2f);
        float ppt = _view.PixelsPerTile;
        ColorRgba tint = GetDaylightTint(world.AuthoritativeTimeHour);
        for (int cy = range.MinY; cy <= range.MaxY; cy++)
        {
            for (int cx = range.MinX; cx <= range.MaxX; cx++)
            {
                if (!_cache.TryGetSlot(cx, cy, out int slotX, out int slotY))
                {
                    continue;
                }

                float tx0 = cx * Chunk2D.Size;
                float ty0 = cy * Chunk2D.Size;
                float x0 = MathF.Max(tx0, minTx);
                float y0 = MathF.Max(ty0, minTy);
                float x1 = MathF.Min(tx0 + Chunk2D.Size, maxTx);
                float y1 = MathF.Min(ty0 + Chunk2D.Size, maxTy);
                if (x1 <= x0 || y1 <= y0)
                {
                    continue;
                }

                RectangleF source = new((slotX * Chunk2D.Size) + (x0 - tx0), (slotY * Chunk2D.Size) + (y0 - ty0), x1 - x0, y1 - y0);
                spriteBatch.Draw(_atlas, _view.Project(x0, y0), source, tint, 0f, Vector2.Zero, new Vector2(ppt, ppt));
            }
        }
    }

    /// <summary>Pass 2: markers, pins, navigation arrows, the player's facing arrow, the north badge and the map border.</summary>
    public void DrawGeometry(
        GeometryBatch batch,
        IWorldTerrainView world,
        INpcCapabilityLookup npcs,
        ulong lockedTargetNetworkId,
        IVectorArtLibrary? art,
        int viewportWidth,
        ExploredMapArchive? archive = null,
        float animTime = 0f)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(npcs);
        RectangleF map = HudLayout.GetMinimapMapRect(viewportWidth, this.ColumnInset);
        ColorRgba wash = GetNightWash(world.AuthoritativeTimeHour);
        if (wash.A > 0)
        {
            batch.FillCircle(map.Center, map.Width * 0.5f, wash, MaskSegments * 4);
        }

        if (world.LocalTreasure is { IsHunting: true } hunt)
        {
            Vector2 centre = _view.Project(hunt.CentreX + 0.5f, hunt.CentreY + 0.5f);
            float half = map.Width * 0.5f * 0.7f; // the square inside the round map
            RectangleF plot = new(map.Center.X - half, map.Center.Y - half, half * 2f, half * 2f);
            TreasureCircle.Draw(batch, centre, hunt.RadiusTiles * _view.PixelsPerTile, in plot);
            Vector2 offset = centre - map.Center;
            if (offset.Length() > (map.Width * 0.5f) - 8f)
            {
                // Off the radar: an arrow on the rim says which way to walk.
                Vector2 direction = Vector2.Normalize(offset);
                MapPinGlyphs.DrawDirectionArrow(batch, map.Center + (direction * ((map.Width * 0.5f) - 8f)), direction, 6.6f, TreasureCircle.Color);
            }
        }

        if (world.WorldBoss is { IsOnMap: true } boss)
        {
            Vector2 spot = _view.Project(boss.Position.X / MathF.Max(1f, world.ChunkWorld.TileSize), boss.Position.Y / MathF.Max(1f, world.ChunkWorld.TileSize));
            Vector2 offset = spot - map.Center;
            float rim = (map.Width * 0.5f) - 9f;
            if (offset.Length() > rim)
            {
                Vector2 direction = Vector2.Normalize(offset);
                MapPinGlyphs.DrawDirectionArrow(batch, map.Center + (direction * rim), direction, 7.4f, WorldBossMarker.Color);
            }
            else
            {
                WorldBossMarker.Draw(batch, spot, 5f, animTime);
            }
        }

        _iconCount = MinimapIconCollector.Collect(world.ChunkWorld, world.RemoteEntities, npcs, lockedTargetNetworkId, in _view, world.ChunkWorld.TileSize, _icons, _balloon.Find(world.ChunkWorld));

        CompiledItemVectorArt? village = null;
        CompiledItemVectorArt? trader = null;
        CompiledItemVectorArt? smith = null;
        _ = art?.TryGetUiIcon("minimap_village", out village);
        _ = art?.TryGetUiIcon("minimap_trader", out trader);
        _ = art?.TryGetUiIcon("minimap_smith", out smith);

        for (int i = 0; i < _iconCount; i++)
        {
            MinimapIcon icon = _icons[i];
            switch (icon.Kind)
            {
                case MinimapIconKind.Village:
                    DrawArtOrDot(batch, village, icon.Position, icon.IsRimHint ? 10f : 15f, s_npc);
                    break;
                case MinimapIconKind.Trader:
                    DrawArtOrDot(batch, trader, icon.Position, 10f, s_npc);
                    break;
                case MinimapIconKind.Blacksmith:
                    DrawArtOrDot(batch, smith, icon.Position, 10f, s_npc);
                    break;
                case MinimapIconKind.CaveEntrance:
                    MapPinGlyphs.DrawCaveEntranceMarker(batch, icon.Position, icon.IsRimHint ? 3.8f : 5.0f);
                    break;
                case MinimapIconKind.CaveExit:
                    if (icon.IsRimHint)
                    {
                        Vector2 offset = icon.Position - map.Center;
                        Vector2 dir = offset.LengthSquared() > 1e-4f ? Vector2.Normalize(offset) : new Vector2(0f, -1f);
                        float pulse = 6.6f + (0.7f * MathF.Sin(animTime * 4.5f));
                        MapPinGlyphs.DrawDirectionArrow(batch, icon.Position, dir, pulse, new ColorRgba(56, 189, 248, 255));
                    }
                    else
                    {
                        MapPinGlyphs.DrawCaveExitMarker(batch, icon.Position, 5.2f);
                    }

                    break;
                case MinimapIconKind.Shrine:
                case MinimapIconKind.Npc:
                case MinimapIconKind.Player:
                case MinimapIconKind.Monster:
                case MinimapIconKind.MonsterElite:
                case MinimapIconKind.MonsterBoss:
                case MinimapIconKind.WanderingTrader:
                case MinimapIconKind.Airship:
                default:
                    MapPinGlyphs.DrawActorMarker(batch, icon.Kind, icon.Position);
                    break;
            }

            if (icon.IsLockedTarget)
            {
                batch.DrawCircle(icon.Position, 5f, s_target, 12, 1.2f);
            }
        }

        for (int i = 0; this.Party is { } party && i < party.Members.Count; i++)
        {
            if (PartyMapMarkers.IsOnMap(party, i))
            {
                Vector2 at = _view.ProjectWorld(new Vector2(party.Members[i].X, party.Members[i].Y), world.ChunkWorld.TileSize);
                PartyMapMarkers.Draw(batch, MinimapIconCollector.ClampToRim(in _view, at), 4f);
            }
        }

        for (int i = 0; i < this.Pings.Count; i++)
        {
            PartyPingView ping = this.Pings[i];
            Vector2 at = _view.Project(ping.TileX + 0.5f, ping.TileY + 0.5f);
            PartyPingMarkers.Draw(batch, MinimapIconCollector.ClampToRim(in _view, at), 5f, ping.Kind);
        }

        if (archive is not null)
        {
            if (archive.LastDeathTile is (float dtx, float dty))
            {
                Vector2 dp = _view.Project(dtx, dty);
                if (_view.IsInside(dp, 5f))
                {
                    MapPinGlyphs.DrawDeathMarker(batch, dp, 4.4f);
                }
            }

            ReadOnlyCollection<MapPinEntry> pins = archive.Pins;
            for (int i = 0; i < pins.Count; i++)
            {
                MapPinEntry pin = pins[i];
                Vector2 pp = _view.Project(pin.TileX, pin.TileY);
                if (_view.IsInside(pp, 5f))
                {
                    MapPinGlyphs.DrawPin(batch, pp, pin.Icon, 5.2f, isActiveRoute: pin.Id == archive.ActivePinId);
                }
            }

            if (archive.TryGetActiveTarget(out MapNavigationTarget target) && target.OtherWorldId is null)
            {
                float tileSize = MathF.Max(1f, world.ChunkWorld.TileSize);
                Vector2 playerTile = world.LocalPlayerInterpolatedPosition / tileSize;
                Vector2 deltaTiles = new(target.TileX - playerTile.X, target.TileY - playerTile.Y);
                Vector2 dir = deltaTiles.LengthSquared() > 1e-4f ? Vector2.Normalize(deltaTiles) : new Vector2(0f, -1f);
                ColorRgba pinColor = MapPinGlyphs.GetPinColor(target.Icon);

                // Clamp directional arrow along the minimap inner border when the target is outside view.
                Vector2 projected = _view.Project(target.TileX, target.TileY);
                if (!_view.IsInside(projected, 7f))
                {
                    Vector2 edgePoint = map.Center + (dir * ((map.Width * 0.5f) - 9f));
                    float pulse = 7.2f + (0.8f * MathF.Sin(animTime * 5f));
                    MapPinGlyphs.DrawDirectionArrow(batch, edgePoint, dir, pulse, pinColor);
                }
            }
        }

        if (world is IWorldQuestView quests && quests.TryGetQuestMarker(out QuestMarker quest))
        {
            Vector2 goal = _view.Project(quest.TileX + 0.5f, quest.TileY + 0.5f);
            if (quest.Kind == QuestMarkerKind.Area)
            {
                float half = map.Width * 0.5f * 0.7f; // the square inside the round map
                RectangleF plot = new(map.Center.X - half, map.Center.Y - half, half * 2f, half * 2f);
                QuestGoalGlyph.DrawArea(batch, goal, QuestMarker.AreaRadiusTiles * _view.PixelsPerTile, in plot);
            }

            if (!_view.IsInside(goal, 7f))
            {
                Vector2 offset = goal - map.Center;
                goal = map.Center + (Vector2.Normalize(offset) * ((map.Width * 0.5f) - 9f));
            }

            QuestGoalGlyph.Draw(batch, goal, 5.5f + (0.6f * MathF.Sin(animTime * 4.5f)));
        }

        DrawPlayerArrow(batch, map.Center, world.LocalFacingDirection);

        // The map is round: the frame's card colour covers the square's corners (terrain, markers and all). A soft
        // inner shadow sinks it into the frame; the border goes on before the north pill so the frame stroke does not
        // cut across the "N"/"B" badge, which sits inside the map rather than on the frame.
        float radius = map.Width * 0.5f;
        DrawRoundMask(batch, in map, s_maskFill);
        for (int i = 0; i < 3; i++)
        {
            ColorRgba shade = s_innerShadow with { A = (byte)(s_innerShadow.A >> i) };
            batch.DrawCircle(map.Center, radius - (i + 1f), shade, MaskSegments * 4, 1f);
        }

        batch.DrawCircle(map.Center, radius, s_mapBorder, MaskSegments * 4, 1.2f);
        Vector2 north = new(map.X + (map.Width * 0.5f), map.Y + NorthBadgeInset);
        batch.FillCircle(north, 9f, s_northBadge, 14);
        batch.DrawCircle(north, 9f, UiPalette.TextWarm, 14, 1.2f);
    }

    /// <summary>
    /// Fills the four corners between the square map and its inscribed circle with <paramref name="fill"/>: a fan of
    /// triangles from each corner to its quarter of the circle.
    /// </summary>
    internal static void DrawRoundMask(GeometryBatch batch, in RectangleF map, ColorRgba fill)
    {
        float r = map.Width * 0.5f;
        Vector2 c = map.Center;
        for (int q = 0; q < 4; q++)
        {
            float sx = (q & 1) == 0 ? 1f : -1f;
            float sy = q < 2 ? 1f : -1f;
            Vector2 corner = c + new Vector2(sx * r, sy * r);
            Vector2 prev = c + new Vector2(sx * r, 0f);
            for (int i = 1; i <= MaskSegments; i++)
            {
                float a = i * (MathF.PI * 0.5f / MaskSegments);
                Vector2 next = c + new Vector2(sx * MathF.Cos(a) * r, sy * MathF.Sin(a) * r);
                batch.FillTriangle(corner, prev, next, fill);
                prev = next;
            }
        }
    }

    /// <summary>
    /// Gets the terrain tint for the world hour: white through the day, a neutral dim at night, blended over the dawn
    /// (<c>5..7</c>) and dusk (<c>17..19</c>) hours. The tint keeps hue (sand stays sand); the night colour comes from
    /// <see cref="GetNightWash"/> laid over the map. Without an authoritative hour the map stays full bright.
    /// </summary>
    internal static ColorRgba GetDaylightTint(float? hour)
    {
        byte value = (byte)MathF.Round(255f * (1f - (NightDim * NightFactor(hour))));
        return new ColorRgba(value, value, value, 255);
    }

    /// <summary>
    /// Gets the translucent night-blue wash drawn over the map: the map colour moves about a fifth of the way toward
    /// night blue at midnight instead of being multiplied by it, which turned warm sand grey.
    /// </summary>
    internal static ColorRgba GetNightWash(float? hour) =>
        new(s_nightWash.R, s_nightWash.G, s_nightWash.B, (byte)MathF.Round(255f * NightWashAlpha * NightFactor(hour)));

    private static float NightFactor(float? hour)
    {
        if (hour is not float h)
        {
            return 0f;
        }

        h = DeterministicMath.WrapHour(h);
        float daylight = h switch
        {
            >= WorldClock.DayStartHour and <= WorldClock.DuskStartHour => 1f,
            > WorldClock.DuskStartHour and < WorldClock.DuskStartHour + TwilightHours => 1f - ((h - WorldClock.DuskStartHour) / TwilightHours),
            > WorldClock.DayStartHour - TwilightHours and < WorldClock.DayStartHour => (h - (WorldClock.DayStartHour - TwilightHours)) / TwilightHours,
            _ => 0f,
        };
        return 1f - daylight;
    }

    /// <summary>Draws the HUD navigation banner compass &amp; player-orbiting guide arrow regardless of minimap toggle.</summary>
    public static void DrawNavigationOverlayGeometry(
        GeometryBatch batch,
        IWorldTerrainView world,
        ExploredMapArchive archive,
        int viewportWidth,
        bool showMinimap,
        float animTime,
        Vector2? playerCanvasPos,
        float minTop = 0f)
    {
        if (!archive.TryGetActiveTarget(out MapNavigationTarget target))
        {
            return;
        }

        float tileSize = MathF.Max(1f, world.ChunkWorld.TileSize);
        Vector2 playerTile = world.LocalPlayerInterpolatedPosition / tileSize;
        Vector2 deltaTiles = new(target.TileX - playerTile.X, target.TileY - playerTile.Y);
        Vector2 dir = deltaTiles.LengthSquared() > 1e-4f ? Vector2.Normalize(deltaTiles) : new Vector2(0f, -1f);
        ColorRgba pinColor = MapPinGlyphs.GetPinColor(target.Icon);

        RectangleF banner = GetNavigationBannerRect(viewportWidth, showMinimap, minTop);
        if (target.OtherWorldId is null)
        {
            MapPinGlyphs.DrawDirectionArrow(batch, new Vector2(banner.X + 16f, banner.Y + (banner.Height * 0.5f)), dir, 7.2f, pinColor);
        }

        RectangleF closeRect = GetNavigationCloseRect(viewportWidth, showMinimap, minTop);
        batch.DrawLine(new Vector2(closeRect.X + 5f, closeRect.Y + 6f), new Vector2(closeRect.Right - 5f, closeRect.Bottom - 6f), UiPalette.TextMuted, 1.4f);
        batch.DrawLine(new Vector2(closeRect.Right - 5f, closeRect.Y + 6f), new Vector2(closeRect.X + 5f, closeRect.Bottom - 6f), UiPalette.TextMuted, 1.4f);

        if (target.OtherWorldId is null && playerCanvasPos is Vector2 pCanvas && deltaTiles.LengthSquared() > 25f)
        {
            float orbit = 54f + (2.5f * MathF.Sin(animTime * 4f));
            MapPinGlyphs.DrawDirectionArrow(batch, pCanvas + (dir * orbit), dir, 8f, pinColor with { A = 215 });
        }
    }

    /// <summary>Pass 3: the north letter on the top edge and tile coordinates in the footer.</summary>
    public void DrawText(SpriteBatch spriteBatch, GameFontSet fonts, IWorldTerrainView world, int viewportWidth)
    {
        ArgumentNullException.ThrowIfNull(fonts);
        ArgumentNullException.ThrowIfNull(world);
        RectangleF frame = HudLayout.GetMinimapFrameRect(viewportWidth, this.ColumnInset);
        RectangleF map = HudLayout.GetMinimapMapRect(viewportWidth, this.ColumnInset);
        ColorRgba outline = UiPalette.TextOutline;
        RectangleF northBox = new(map.X + (map.Width * 0.5f) - 9f, map.Y + NorthBadgeInset - 9f, 18f, 18f);
        NineSliceUiSkin.DrawCenteredText(spriteBatch, fonts.Ui, GameText.Get("minimap.north"), in northBox, UiPalette.TextWarm, outline, 0.85f);

        float tileSize = MathF.Max(1f, world.ChunkWorld.TileSize);
        Vector2 pos = world.LocalPlayerInterpolatedPosition;
        int tileX = (int)MathF.Floor(pos.X / tileSize);
        int tileY = (int)MathF.Floor(pos.Y / tileSize);
        Span<char> coordBuf = stackalloc char[32];
        ReadOnlySpan<char> coords = FormatCoordinates(tileX, tileY, coordBuf);
        if (!coords.IsEmpty)
        {
            RectangleF footerBox = new(map.X, map.Bottom + 1f, map.Width, frame.Bottom - map.Bottom - 2f);
            NineSliceUiSkin.DrawCenteredText(spriteBatch, fonts.NumericCaption, coords, in footerBox, UiPalette.TextMuted, outline);
        }
    }

    /// <summary>Draws the active route banner label and distance without per-frame heap allocations.</summary>
    public void DrawNavigationBannerText(
        SpriteBatch spriteBatch,
        GameFontSet fonts,
        IWorldTerrainView world,
        ExploredMapArchive archive,
        int viewportWidth,
        bool showMinimap,
        float minTop = 0f)
    {
        if (!archive.TryGetActiveTarget(out MapNavigationTarget target))
        {
            return;
        }

        ColorRgba outline = UiPalette.TextOutline;
        RectangleF banner = GetNavigationBannerRect(viewportWidth, showMinimap, minTop);
        ReadOnlySpan<char> label = target.Label.AsSpan(0, Math.Min(15, target.Label.Length));
        spriteBatch.DrawOutlinedString(fonts.Ui, label, new Vector2(banner.X + 30f, banner.Y + 4f), UiPalette.TextPrimary, outline, 1, 0.78f);

        float tileSize = MathF.Max(1f, world.ChunkWorld.TileSize);
        int distTiles = Math.Max(0, (int)MathF.Round(Vector2.Distance(world.LocalPlayerInterpolatedPosition / tileSize, new Vector2(target.TileX, target.TileY))));
        Span<char> distBuf = stackalloc char[48];
        ReadOnlySpan<char> distText = this.DescribeRoute(in target, distTiles, distBuf);
        if (!distText.IsEmpty)
        {
            spriteBatch.DrawOutlinedString(fonts.NumericCaption, distText, new Vector2(banner.X + 30f, banner.Y + 18f), MapPinGlyphs.GetPinColor(target.Icon), outline, 1, 1f);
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

        int length = Math.Min(place.Length, buffer.Length - 10);
        place[..length].CopyTo(buffer);
        buffer[length++] = ' ';
        buffer[length++] = ' ';
        _ = (target.SecondsLeft / 60).TryFormat(buffer[length..], out int minutes, provider: CultureInfo.InvariantCulture);
        length += minutes;
        buffer[length++] = ':';
        _ = (target.SecondsLeft % 60).TryFormat(buffer[length..], out int seconds, "00", CultureInfo.InvariantCulture);
        return buffer[..(length + seconds)];
    }

    /// <summary>Formats integer distance plus unit suffix into <paramref name="buffer"/> without allocating.</summary>
    internal static ReadOnlySpan<char> FormatDistance(int distanceTiles, string unit, Span<char> buffer)
    {
        if (!distanceTiles.TryFormat(buffer, out int len, provider: CultureInfo.InvariantCulture))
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

    /// <summary>Formats tile coordinates as <c>"X, Y"</c> into <paramref name="buffer"/> without allocating.</summary>
    internal static ReadOnlySpan<char> FormatCoordinates(int tileX, int tileY, Span<char> buffer)
    {
        if (!tileX.TryFormat(buffer, out int xLen, provider: CultureInfo.InvariantCulture) || xLen + 2 >= buffer.Length)
        {
            return [];
        }

        buffer[xLen] = ',';
        buffer[xLen + 1] = ' ';
        return tileY.TryFormat(buffer[(xLen + 2)..], out int yLen, provider: CultureInfo.InvariantCulture)
            ? buffer[..(xLen + 2 + yLen)]
            : [];
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        if (!_disposed)
        {
            _atlas?.Dispose();
            _atlas = null;
            _disposed = true;
        }
    }

    /// <summary>Returns the three corners of the player arrow (tip first) for a facing direction; south when unknown.</summary>
    internal static (Vector2 Tip, Vector2 Left, Vector2 Right) GetArrow(Vector2 center, Vector2 facing)
    {
        Vector2 d = facing.LengthSquared() > 1e-6f ? Vector2.Normalize(facing) : new Vector2(0f, 1f);
        Vector2 side = new(-d.Y, d.X);
        return (center + (d * 7f), center - (d * 4f) + (side * 4.6f), center - (d * 4f) - (side * 4.6f));
    }

    private static void DrawPlayerArrow(GeometryBatch batch, Vector2 center, Vector2 facing)
    {
        (Vector2 tip, Vector2 left, Vector2 right) = GetArrow(center, facing);
        const float outlineGrow = 1.35f;
        batch.FillTriangle(
            center + ((tip - center) * outlineGrow),
            center + ((left - center) * outlineGrow),
            center + ((right - center) * outlineGrow),
            s_arrowOutline);
        batch.FillTriangle(tip, left, right, s_playerFill);
    }

    private static void DrawArtOrDot(GeometryBatch batch, CompiledItemVectorArt? art, Vector2 position, float size, ColorRgba fallback)
    {
        if (art is not null)
        {
            VectorRigRenderer.DrawItemIcon(batch, art, position, size);
        }
        else
        {
            batch.FillCircle(position, 3f, fallback, 10);
        }
    }

    private void EnsureAtlas()
    {
        if (_atlas is not null || _device.Gl is null || _disposed)
        {
            return;
        }

        _atlas = new Texture2D(
            _device.Gl,
            _device.StateCache,
            MinimapTerrainCache.AtlasSize,
            MinimapTerrainCache.AtlasSize,
            TextureFormat.Rgba8,
            TextureFilter.Nearest,
            TextureWrap.ClampToEdge);
        _cache.Clear();
    }
}

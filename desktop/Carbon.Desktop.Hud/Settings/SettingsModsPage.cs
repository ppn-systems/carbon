// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Configuration.Modding;
using Carbon.Configuration.Modding.Assets;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Ui.Menu;
using Carbon.Desktop.Ui.Menu.Widgets;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Graphics.OpenGL.Abstractions;
using Carbon.Graphics.OpenGL.Textures;
using static Carbon.Desktop.Hud.Settings.SettingsModalLayout;

namespace Carbon.Desktop.Hud.Settings;

/// <summary>
/// Renders and handles input for the in-game Pause Settings <see cref="SettingsPage.Mods"/> sub-page
/// in Minecraft's 2-column Available/Selected layout (ADR-071).
/// </summary>
internal static class SettingsModsPage
{
    internal const int VisibleRows = 5;
    private const float PadX = 24f;
    private const float ColGap = 20f;
    private const float ColW = (ModsPanelW - (PadX * 2f) - ColGap) * 0.5f; // 406f
    private const float LeftColOffset = PadX;
    private const float RightColOffset = PadX + ColW + ColGap;
    private const float HeaderOffsetY = 52f;
    private const float HeaderH = 28f;
    private const float ListOffsetY = 86f;
    private const float ListH = 340f;
    private const float RowPadY = 6f;
    private const float RowHeight = 62f;
    private const float RowGap = 4f;
    private const float EmblemSize = 44f;
    private const string CarbonDefaultId = "carbon_default";

    private static readonly ColorRgba s_headerStripFill = new(14, 19, 29, 232);
    private static readonly ColorRgba s_selectedRowFill = new(27, 36, 52, 245);
    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<LocalModListItem, ItemTextCache> s_itemTextCache = new();

    /// <summary>The page's own texts: one set per window that draws it.</summary>
    internal sealed class TextCache
    {
        public CachedText AvailableHeader { get; } = new();

        public CachedText SelectedHeader { get; } = new();

        public CachedLabel<(string Version, int LocaleVersion)> Version { get; } = new();
    }

    private sealed class ItemTextCache
    {
        public int LocaleVersion = -1;
        public IReadOnlyList<string>? Missing;
        public bool IsApiCompatible;
        public string Description = string.Empty;
        public bool IsWarning;
        public string? WarnBadge;
        public string VersionText = string.Empty;
    }

    private static ItemTextCache GetItemTextCache(LocalModListItem item)
    {
        ItemTextCache cache = s_itemTextCache.GetOrCreateValue(item);
        int localeVer = GameText.Current.Version;
        // The mod state replaces the list of missing packs when the choices change what is missing.
        if (cache.LocaleVersion != localeVer || !ReferenceEquals(cache.Missing, item.MissingDependencies) || cache.IsApiCompatible != item.IsApiCompatible)
        {
            cache.LocaleVersion = localeVer;
            cache.Missing = item.MissingDependencies;
            cache.IsApiCompatible = item.IsApiCompatible;
            cache.VersionText = string.IsNullOrWhiteSpace(item.Version)
                ? string.Empty
                : GameText.Format("settings.mods_version", new TextArg("version", item.Version));
            if (!item.IsApiCompatible)
            {
                cache.Description = GameText.Format(
                    "settings.mods_warn_api",
                    new TextArg("expected", ModManifest.CurrentCarbonApiVersion),
                    new TextArg("actual", item.CarbonApiVersion));
                cache.IsWarning = true;
                cache.WarnBadge = GameText.Get("settings.mods_badge_warn_api");
            }
            else if (item.MissingDependencies.Count > 0)
            {
                cache.Description = GameText.Format(
                    "settings.mods_warn_deps",
                    new TextArg("deps", string.Join(", ", item.MissingDependencies)));
                cache.IsWarning = true;
                cache.WarnBadge = GameText.Get("settings.mods_badge_warn_deps");
            }
            else
            {
                cache.Description = string.IsNullOrWhiteSpace(item.Description) ? item.Id : item.Description;
                cache.IsWarning = false;
                cache.WarnBadge = null;
            }
        }

        return cache;
    }
    private static readonly ColorRgba s_lockedRowFill = new(15, 21, 32, 236);
    private static readonly ColorRgba s_artPillFill = new(24, 72, 56, 225);
    private static readonly ColorRgba s_artPillBorder = new(82, 168, 128, 225);
    private static readonly ColorRgba s_cfgPillFill = new(78, 56, 24, 225);
    private static readonly ColorRgba s_cfgPillBorder = new(184, 140, 68, 225);
    private static readonly ColorRgba s_scrPillFill = new(58, 38, 86, 225);
    private static readonly ColorRgba s_scrPillBorder = new(152, 114, 212, 225);
    private static readonly ColorRgba s_serverPillFill = new(18, 66, 76, 232);
    private static readonly ColorRgba s_serverPillBorder = new(78, 178, 186, 232);
    private static readonly ColorRgba s_basePillFill = new(60, 50, 28, 232);
    private static readonly ColorRgba s_basePillBorder = new(178, 146, 76, 232);
    private static readonly ColorRgba s_warnBorder = new(214, 142, 56, 235);
    private static readonly ColorRgba s_warnPillFill = new(92, 52, 20, 235);
    private static readonly ColorRgba s_warnPillBorder = new(226, 152, 62, 235);
    private static readonly ColorRgba s_warnTextColor = new(250, 198, 108, 255);

    /// <summary>Computes the emblem rectangle for visible slot <paramref name="slot"/> in Available (tests).</summary>
    internal static RectangleF GetAvailableEmblemRect(float ox, float oy, int slot) =>
        ComputeEmblemRect(ComputeAvailableRowRect(ox, oy, slot));

    /// <summary>Computes the emblem rectangle for visible slot <paramref name="slot"/> in Selected (tests).</summary>
    internal static RectangleF GetSelectedEmblemRect(float ox, float oy, int slot) =>
        ComputeEmblemRect(ComputeSelectedRowRect(ox, oy, slot));

    /// <summary>Handles clicks on the 2-column Available/Selected lists.</summary>
    internal static SettingsModalAction HandleClick(Vector2 mousePos, SettingsModState modState, float ox, float oy)
    {
        ArgumentNullException.ThrowIfNull(modState);

        int availTotal = CountAvailable(modState);
        int availVisible = Math.Min(VisibleRows, Math.Max(0, availTotal - modState.AvailableScroll));
        for (int slot = 0; slot < availVisible; slot++)
        {
            RectangleF rowRect = ComputeAvailableRowRect(ox, oy, slot);
            if (!rowRect.Contains(mousePos))
            {
                continue;
            }

            LocalModListItem? item = GetAvailableAt(modState, modState.AvailableScroll + slot);
            if (item is not null && modState.EnableLocalById(item.Id))
            {
                ClampScroll(modState);
                return SettingsModalAction.SettingChanged;
            }

            return SettingsModalAction.None;
        }

        int selTotal = CountSelected(modState);
        int selVisible = Math.Min(VisibleRows, Math.Max(0, selTotal - modState.SelectedScroll));
        for (int slot = 0; slot < selVisible; slot++)
        {
            RectangleF rowRect = ComputeSelectedRowRect(ox, oy, slot);
            if (!rowRect.Contains(mousePos))
            {
                continue;
            }

            SelectedEntry entry = GetSelectedAt(modState, modState.SelectedScroll + slot);
            if (entry.Kind != ModPackEmblemKind.Local)
            {
                return SettingsModalAction.None;
            }

            int localIdx = modState.IndexOfLocal(entry.Id);
            bool canUp = localIdx > 0;
            bool canDown = localIdx >= 0 && (localIdx + 1) < modState.EnabledLocalCount;
            RectangleF emblemRect = ComputeEmblemRect(in rowRect);
            SelectedEmblemAction action = ModPackEmblemRenderer.HitTestSelectedEmblem(in emblemRect, mousePos, canUp, canDown);

            bool changed = action switch
            {
                SelectedEmblemAction.MoveLeft => modState.DisableLocalById(entry.Id),
                SelectedEmblemAction.MoveUp => modState.MovePriorityUpById(entry.Id),
                SelectedEmblemAction.MoveDown => modState.MovePriorityDownById(entry.Id),
                SelectedEmblemAction.None or _ => false,
            };

            if (changed)
            {
                ClampScroll(modState);
                return SettingsModalAction.SettingChanged;
            }

            return SettingsModalAction.None;
        }

        return SettingsModalAction.None;
    }

    /// <summary>Handles mouse-wheel scrolling over the hovered column.</summary>
    internal static bool HandleScroll(int wheelDelta, Vector2 mousePos, SettingsModState modState, float ox, float oy)
    {
        ArgumentNullException.ThrowIfNull(modState);

        if (wheelDelta == 0)
        {
            return false;
        }

        int step = wheelDelta > 0 ? 1 : -1;
        RectangleF availList = ComputeAvailableListRect(ox, oy);
        RectangleF selList = ComputeSelectedListRect(ox, oy);

        if (availList.Contains(mousePos))
        {
            int maxScroll = Math.Max(0, CountAvailable(modState) - VisibleRows);
            int next = Math.Clamp(modState.AvailableScroll + step, 0, maxScroll);
            if (next != modState.AvailableScroll)
            {
                modState.AvailableScroll = next;
                return true;
            }
        }
        else if (selList.Contains(mousePos))
        {
            int maxScroll = Math.Max(0, CountSelected(modState) - VisibleRows);
            int next = Math.Clamp(modState.SelectedScroll + step, 0, maxScroll);
            if (next != modState.SelectedScroll)
            {
                modState.SelectedScroll = next;
                return true;
            }
        }

        return false;
    }

    /// <summary>Draws the panel window, headers, list inset frames, and row card backgrounds.</summary>
    internal static void DrawSkin(
        SpriteBatch spriteBatch,
        NineSliceUiSkin skin,
        SettingsModState modState,
        float ox,
        float oy,
        Vector2? mouseScreenPos,
        ModPackIconCache? iconCache = null,
        IGraphicsDevice? device = null)
    {
        ArgumentNullException.ThrowIfNull(modState);

        RectangleF frame = new(ox, oy, ModsPanelW, ModsPanelH);
        skin.DrawWindow(spriteBatch, in frame, UiPalette.BorderOuter);

        RectangleF availHeader = new(ox + LeftColOffset, oy + HeaderOffsetY, ColW, HeaderH);
        RectangleF selHeader = new(ox + RightColOffset, oy + HeaderOffsetY, ColW, HeaderH);
        skin.DrawInset(spriteBatch, in availHeader, s_headerStripFill, UiPalette.BorderSubtle);
        skin.DrawInset(spriteBatch, in selHeader, s_headerStripFill, UiPalette.BorderSubtle);

        RectangleF availList = ComputeAvailableListRect(ox, oy);
        RectangleF selList = ComputeSelectedListRect(ox, oy);
        skin.DrawInset(spriteBatch, in availList, UiPalette.SlotFill, UiPalette.BorderSubtle);
        skin.DrawInset(spriteBatch, in selList, UiPalette.SlotFill, UiPalette.BorderSubtle);

        ClampScroll(modState);

        // Group all UiSkin button draws before custom mod icons to minimize SpriteBatch texture swaps.
        int availTotal = CountAvailable(modState);
        int availVisible = Math.Min(VisibleRows, Math.Max(0, availTotal - modState.AvailableScroll));
        for (int slot = 0; slot < availVisible; slot++)
        {
            LocalModListItem? item = GetAvailableAt(modState, modState.AvailableScroll + slot);
            RectangleF rowRect = ComputeAvailableRowRect(ox, oy, slot);
            bool hovered = mouseScreenPos.HasValue && rowRect.Contains(mouseScreenPos.Value);
            ColorRgba border = item is { HasWarning: true }
                ? s_warnBorder
                : (hovered ? MenuPalette.HoverBorder : UiPalette.BorderSubtle);
            skin.DrawButton(
                spriteBatch,
                in rowRect,
                hovered ? s_selectedRowFill : UiPalette.CardFill,
                border);
        }

        int selTotal = CountSelected(modState);
        int selVisible = Math.Min(VisibleRows, Math.Max(0, selTotal - modState.SelectedScroll));
        for (int slot = 0; slot < selVisible; slot++)
        {
            SelectedEntry entry = GetSelectedAt(modState, modState.SelectedScroll + slot);
            RectangleF rowRect = ComputeSelectedRowRect(ox, oy, slot);
            bool locked = entry.Kind != ModPackEmblemKind.Local;
            bool hovered = !locked && mouseScreenPos.HasValue && rowRect.Contains(mouseScreenPos.Value);
            bool hasWarning = entry.LocalItem is { HasWarning: true };
            ColorRgba border = hasWarning
                ? s_warnBorder
                : (hovered ? MenuPalette.HoverBorder : UiPalette.BorderSubtle);
            skin.DrawButton(
                spriteBatch,
                in rowRect,
                locked ? s_lockedRowFill : (hovered ? s_selectedRowFill : UiPalette.CardFill),
                border);
        }

        for (int slot = 0; slot < availVisible; slot++)
        {
            LocalModListItem? item = GetAvailableAt(modState, modState.AvailableScroll + slot);
            DrawCustomIconIfPresent(spriteBatch, ComputeAvailableRowRect(ox, oy, slot), item?.IconPath, iconCache, device);
        }

        for (int slot = 0; slot < selVisible; slot++)
        {
            SelectedEntry entry = GetSelectedAt(modState, modState.SelectedScroll + slot);
            if (entry.Kind == ModPackEmblemKind.Local)
            {
                DrawCustomIconIfPresent(spriteBatch, ComputeSelectedRowRect(ox, oy, slot), entry.LocalItem?.IconPath, iconCache, device);
            }
        }
    }

    /// <summary>Draws procedural pack emblems, Minecraft hover arrow overlays, lock badges, pills, and scrollbars.</summary>
    internal static void DrawGeometry(
        GeometryBatch geometry,
        BitmapFont font,
        SettingsModState modState,
        float ox,
        float oy,
        Vector2? mouseScreenPos,
        ModPackIconCache? iconCache = null,
        IGraphicsDevice? device = null)
    {
        ArgumentNullException.ThrowIfNull(geometry);
        ArgumentNullException.ThrowIfNull(font);
        ArgumentNullException.ThrowIfNull(modState);

        ClampScroll(modState);
        Vector2 mouse = mouseScreenPos ?? new Vector2(-1000f, -1000f);

        int availTotal = CountAvailable(modState);
        int availVisible = Math.Min(VisibleRows, Math.Max(0, availTotal - modState.AvailableScroll));
        for (int slot = 0; slot < availVisible; slot++)
        {
            LocalModListItem? item = GetAvailableAt(modState, modState.AvailableScroll + slot);
            if (item is null)
            {
                continue;
            }

            RectangleF rowRect = ComputeAvailableRowRect(ox, oy, slot);
            bool hovered = rowRect.Contains(mouse);
            RectangleF emblemRect = ComputeEmblemRect(in rowRect);
            if (iconCache?.GetOrLoad(device, item.IconPath) is not null)
            {
                ModPackEmblemRenderer.DrawEmblemFrame(geometry, in emblemRect, hovered);
            }
            else
            {
                ModPackEmblemRenderer.DrawEmblem(geometry, in emblemRect, item.Id, ModPackEmblemKind.Local, hovered);
            }

            if (hovered)
            {
                ModPackEmblemRenderer.DrawAvailableOverlay(geometry, in emblemRect, emblemRect.Contains(mouse));
            }

            DrawCapabilityPillsGeometry(
                geometry,
                font,
                in rowRect,
                item.HasAssets,
                item.HasConfig,
                item.HasScripts,
                ResolveWarnBadge(item));
        }

        int selTotal = CountSelected(modState);
        int selVisible = Math.Min(VisibleRows, Math.Max(0, selTotal - modState.SelectedScroll));
        for (int slot = 0; slot < selVisible; slot++)
        {
            SelectedEntry entry = GetSelectedAt(modState, modState.SelectedScroll + slot);
            RectangleF rowRect = ComputeSelectedRowRect(ox, oy, slot);
            bool locked = entry.Kind != ModPackEmblemKind.Local;
            bool hovered = !locked && rowRect.Contains(mouse);
            RectangleF emblemRect = ComputeEmblemRect(in rowRect);

            if (!locked && iconCache?.GetOrLoad(device, entry.LocalItem?.IconPath) is not null)
            {
                ModPackEmblemRenderer.DrawEmblemFrame(geometry, in emblemRect, hovered);
            }
            else
            {
                ModPackEmblemRenderer.DrawEmblem(geometry, in emblemRect, entry.Id, entry.Kind, hovered);
            }

            if (hovered)
            {
                int localIdx = modState.IndexOfLocal(entry.Id);
                bool canUp = localIdx > 0;
                bool canDown = localIdx >= 0 && (localIdx + 1) < modState.EnabledLocalCount;
                SelectedEmblemAction hoverAction = ModPackEmblemRenderer.HitTestSelectedEmblem(in emblemRect, mouse, canUp, canDown);
                ModPackEmblemRenderer.DrawSelectedOverlay(geometry, in emblemRect, canUp, canDown, hoverAction);
            }

            if (locked)
            {
                RectangleF lockRect = new(rowRect.Right - 22f, rowRect.Y + 9f, 12f, 12f);
                ModPackEmblemRenderer.DrawLockIcon(geometry, in lockRect, UiPalette.TextMuted);

                string badgeText = entry.Kind == ModPackEmblemKind.ServerSynced
                    ? GameText.Get("settings.mods_badge_server")
                    : GameText.Get("settings.mods_badge_base");
                float pillW = font.MeasureString(badgeText, TextLayoutOptions.Default, UiMetrics.CaptionScale).Width + 10f;
                RectangleF pill = new(rowRect.Right - pillW - 10f, rowRect.Bottom - 22f, pillW, 15f);
                ColorRgba fill = entry.Kind == ModPackEmblemKind.ServerSynced ? s_serverPillFill : s_basePillFill;
                ColorRgba border = entry.Kind == ModPackEmblemKind.ServerSynced ? s_serverPillBorder : s_basePillBorder;
                ModPackEmblemRenderer.DrawPill(geometry, in pill, fill, border);
            }
            else if (entry.LocalItem is not null)
            {
                DrawCapabilityPillsGeometry(
                    geometry,
                    font,
                    in rowRect,
                    entry.LocalItem.HasAssets,
                    entry.LocalItem.HasConfig,
                    entry.LocalItem.HasScripts,
                    ResolveWarnBadge(entry.LocalItem));
            }
        }

        RectangleF availList = ComputeAvailableListRect(ox, oy);
        MenuListScrollbar.ComputeGeometry(
            availList.Right - 9f,
            availList.Y + 6f,
            availList.Height - 12f,
            availTotal,
            VisibleRows,
            modState.AvailableScroll,
            out RectangleF availTrack,
            out RectangleF availThumb);
        if (availTrack.Width > 0f)
        {
            geometry.FillRectangle(in availTrack, UiPalette.BarTrack);
            geometry.FillRectangle(in availThumb, UiPalette.BorderActive);
        }

        RectangleF selList = ComputeSelectedListRect(ox, oy);
        MenuListScrollbar.ComputeGeometry(
            selList.Right - 9f,
            selList.Y + 6f,
            selList.Height - 12f,
            selTotal,
            VisibleRows,
            modState.SelectedScroll,
            out RectangleF selTrack,
            out RectangleF selThumb);
        if (selTrack.Width > 0f)
        {
            geometry.FillRectangle(in selTrack, UiPalette.BarTrack);
            geometry.FillRectangle(in selThumb, UiPalette.BorderActive);
        }
    }

    /// <summary>Draws column headers, pack names/versions/descriptions, and badges.</summary>
    internal static void DrawText(
        SpriteBatch spriteBatch,
        BitmapFont font,
        SettingsModState modState,
        float ox,
        float oy,
        ColorRgba black,
        ref BadgeWidthCache badgeCache,
        TextCache texts)
    {
        ArgumentNullException.ThrowIfNull(modState);
        ArgumentNullException.ThrowIfNull(texts);

        int availTotal = CountAvailable(modState);
        int selTotal = CountSelected(modState);

        RectangleF availHeader = new(ox + LeftColOffset, oy + HeaderOffsetY, ColW, HeaderH);
        RectangleF selHeader = new(ox + RightColOffset, oy + HeaderOffsetY, ColW, HeaderH);
        NineSliceUiSkin.DrawCenteredText(
            spriteBatch,
            font,
            texts.AvailableHeader.Format("settings.mods_available_header", new TextArg("count", availTotal)),
            in availHeader,
            UiPalette.TextWarm,
            black,
            0.90f);
        NineSliceUiSkin.DrawCenteredText(
            spriteBatch,
            font,
            texts.SelectedHeader.Format("settings.mods_selected_header", new TextArg("count", selTotal)),
            in selHeader,
            UiPalette.TextWarm,
            black,
            0.90f);

        if (availTotal == 0)
        {
            RectangleF emptyRect = new(ox + LeftColOffset + 16f, oy + ListOffsetY + 20f, ColW - 32f, 52f);
            NineSliceUiSkin.DrawCenteredTruncatedText(
                spriteBatch,
                font,
                GameText.Get("settings.mods_available_empty"),
                in emptyRect,
                emptyRect.Width - 16f,
                UiPalette.TextMuted,
                black,
                0.82f);
        }
        else
        {
            int availVisible = Math.Min(VisibleRows, Math.Max(0, availTotal - modState.AvailableScroll));
            for (int slot = 0; slot < availVisible; slot++)
            {
                LocalModListItem? item = GetAvailableAt(modState, modState.AvailableScroll + slot);
                if (item is null)
                {
                    continue;
                }

                RectangleF rowRect = ComputeAvailableRowRect(ox, oy, slot);
                (string descText, bool descWarn, string? warnBadge) = ResolveDescriptionAndWarn(item);
                DrawRowText(
                    spriteBatch,
                    font,
                    black,
                    ref badgeCache,
                    texts,
                    in rowRect,
                    item.Name,
                    item.Version,
                    descText,
                    descWarn,
                    warnBadge,
                    ModPackEmblemKind.Local,
                    item.HasAssets,
                    item.HasConfig,
                    item.HasScripts);
            }
        }

        int selVisible = Math.Min(VisibleRows, Math.Max(0, selTotal - modState.SelectedScroll));
        for (int slot = 0; slot < selVisible; slot++)
        {
            SelectedEntry entry = GetSelectedAt(modState, modState.SelectedScroll + slot);
            RectangleF rowRect = ComputeSelectedRowRect(ox, oy, slot);
            string descText = entry.Description;
            bool descWarn = false;
            string? warnBadge = null;
            if (entry.LocalItem is not null)
            {
                (descText, descWarn, warnBadge) = ResolveDescriptionAndWarn(entry.LocalItem);
            }

            DrawRowText(
                spriteBatch,
                font,
                black,
                ref badgeCache,
                texts,
                in rowRect,
                entry.Name,
                entry.Version,
                descText,
                descWarn,
                warnBadge,
                entry.Kind,
                entry.LocalItem?.HasAssets ?? false,
                entry.LocalItem?.HasConfig ?? false,
                entry.LocalItem?.HasScripts ?? false);
        }
    }

    private static void DrawRowText(
        SpriteBatch spriteBatch,
        BitmapFont font,
        ColorRgba black,
        ref BadgeWidthCache badgeCache,
        TextCache texts,
        in RectangleF rowRect,
        string name,
        string version,
        string description,
        bool isWarningDescription,
        string? warnBadge,
        ModPackEmblemKind kind,
        bool hasAssets,
        bool hasConfig,
        bool hasScripts)
    {
        float textX = rowRect.X + EmblemSize + 18f;
        float rightEdge = rowRect.Right - (kind == ModPackEmblemKind.Local ? 10f : 28f);
        string verText = string.IsNullOrWhiteSpace(version)
            ? string.Empty
            : GetVersionText(texts, version);
        float verWidth = string.IsNullOrEmpty(verText) ? 0f : font.MeasureString(verText, TextLayoutOptions.Default, 0.76f).Width;

        float nameMaxW = MathF.Max(48f, rightEdge - textX - (verWidth > 0f ? verWidth + 8f : 0f));
        ColorRgba titleColor = kind == ModPackEmblemKind.Local ? UiPalette.TextPrimary : UiPalette.TextWarm;
        NineSliceUiSkin.DrawTruncatedOutlinedString(
            spriteBatch,
            font,
            name,
            new Vector2(textX, rowRect.Y + 9f),
            nameMaxW,
            titleColor,
            black,
            0.88f);

        if (!string.IsNullOrEmpty(verText))
        {
            float nameDrawW = MathF.Min(nameMaxW, font.MeasureString(name, TextLayoutOptions.Default, 0.88f).Width);
            NineSliceUiSkin.DrawTruncatedOutlinedString(
                spriteBatch,
                font,
                verText,
                new Vector2(textX + nameDrawW + 6f, rowRect.Y + 11f),
                verWidth + 4f,
                UiPalette.TextMuted,
                black,
                0.76f);
        }

        float badgeSpan = MeasureCapabilityBadgesWidth(ref badgeCache, font, kind, hasAssets, hasConfig, hasScripts, warnBadge);
        float descMaxW = MathF.Max(48f, rowRect.Right - 10f - badgeSpan - 6f - textX);
        NineSliceUiSkin.DrawTruncatedOutlinedString(
            spriteBatch,
            font,
            description,
            new Vector2(textX, rowRect.Y + 34f),
            descMaxW,
            isWarningDescription ? s_warnTextColor : UiPalette.TextMuted,
            black,
            0.76f);

        if (kind == ModPackEmblemKind.Local)
        {
            DrawCapabilityBadgesText(spriteBatch, font, black, in rowRect, hasAssets, hasConfig, hasScripts, warnBadge);
        }
        else
        {
            string badgeText = kind == ModPackEmblemKind.ServerSynced
                ? GameText.Get("settings.mods_badge_server")
                : GameText.Get("settings.mods_badge_base");
            float pillW = font.MeasureString(badgeText, TextLayoutOptions.Default, UiMetrics.CaptionScale).Width + 10f;
            RectangleF pill = new(rowRect.Right - pillW - 10f, rowRect.Bottom - 22f, pillW, 15f);
            NineSliceUiSkin.DrawCenteredText(spriteBatch, font, badgeText, in pill, UiPalette.TextPrimary, black, UiMetrics.CaptionScale);
        }
    }

    internal static void DrawCapabilityPillsGeometry(
        GeometryBatch geometry,
        BitmapFont font,
        in RectangleF rowRect,
        bool hasAssets,
        bool hasConfig,
        bool hasScripts,
        string? warnBadge,
        float rightInset = 10f,
        float bottomOffset = 22f,
        float pillHeight = 15f,
        float pillPad = 10f,
        float pillGap = 4f,
        float scale = UiMetrics.CaptionScale)
    {
        float cursorX = rowRect.Right - rightInset;
        float pillY = rowRect.Bottom - bottomOffset;

        if (hasScripts)
        {
            DrawCapabilityPill(geometry, font, GameText.Get("settings.mods_badge_scripts"), ref cursorX, pillY, pillHeight, pillPad, pillGap, scale, s_scrPillFill, s_scrPillBorder);
        }

        if (hasConfig)
        {
            DrawCapabilityPill(geometry, font, GameText.Get("settings.mods_badge_config"), ref cursorX, pillY, pillHeight, pillPad, pillGap, scale, s_cfgPillFill, s_cfgPillBorder);
        }

        if (hasAssets)
        {
            DrawCapabilityPill(geometry, font, GameText.Get("settings.mods_badge_assets"), ref cursorX, pillY, pillHeight, pillPad, pillGap, scale, s_artPillFill, s_artPillBorder);
        }

        if (!string.IsNullOrEmpty(warnBadge))
        {
            DrawCapabilityPill(geometry, font, warnBadge, ref cursorX, pillY, pillHeight, pillPad, 0f, scale, s_warnPillFill, s_warnPillBorder);
        }
    }

    private static void DrawCapabilityPill(
        GeometryBatch geometry,
        BitmapFont font,
        string label,
        ref float cursorX,
        float pillY,
        float pillHeight,
        float pillPad,
        float pillGap,
        float scale,
        ColorRgba fill,
        ColorRgba border)
    {
        float w = font.MeasureString(label, TextLayoutOptions.Default, scale).Width + pillPad;
        cursorX -= w;
        RectangleF pill = new(cursorX, pillY, w, pillHeight);
        ModPackEmblemRenderer.DrawPill(geometry, in pill, fill, border);
        cursorX -= pillGap;
    }

    internal static void DrawCapabilityBadgesText(
        SpriteBatch spriteBatch,
        BitmapFont font,
        ColorRgba black,
        in RectangleF rowRect,
        bool hasAssets,
        bool hasConfig,
        bool hasScripts,
        string? warnBadge,
        float rightInset = 10f,
        float bottomOffset = 22f,
        float pillHeight = 15f,
        float pillPad = 10f,
        float pillGap = 4f,
        float scale = UiMetrics.CaptionScale)
    {
        float cursorX = rowRect.Right - rightInset;
        float pillY = rowRect.Bottom - bottomOffset;

        if (hasScripts)
        {
            DrawCapabilityBadgeText(spriteBatch, font, black, GameText.Get("settings.mods_badge_scripts"), UiPalette.TextPrimary, ref cursorX, pillY, pillHeight, pillPad, pillGap, scale);
        }

        if (hasConfig)
        {
            DrawCapabilityBadgeText(spriteBatch, font, black, GameText.Get("settings.mods_badge_config"), UiPalette.TextPrimary, ref cursorX, pillY, pillHeight, pillPad, pillGap, scale);
        }

        if (hasAssets)
        {
            DrawCapabilityBadgeText(spriteBatch, font, black, GameText.Get("settings.mods_badge_assets"), UiPalette.TextPrimary, ref cursorX, pillY, pillHeight, pillPad, pillGap, scale);
        }

        if (!string.IsNullOrEmpty(warnBadge))
        {
            DrawCapabilityBadgeText(spriteBatch, font, black, warnBadge, s_warnTextColor, ref cursorX, pillY, pillHeight, pillPad, 0f, scale);
        }
    }

    private static void DrawCapabilityBadgeText(
        SpriteBatch spriteBatch,
        BitmapFont font,
        ColorRgba black,
        string label,
        ColorRgba color,
        ref float cursorX,
        float pillY,
        float pillHeight,
        float pillPad,
        float pillGap,
        float scale)
    {
        float w = font.MeasureString(label, TextLayoutOptions.Default, scale).Width + pillPad;
        cursorX -= w;
        RectangleF pill = new(cursorX, pillY, w, pillHeight);
        NineSliceUiSkin.DrawCenteredText(spriteBatch, font, label, in pill, color, black, scale);
        cursorX -= pillGap;
    }

    internal struct BadgeWidthCache
    {
        public BitmapFont? Font;
        public float Scale;
        public int Locale;
        public float ScriptsTextW;
        public float ConfigTextW;
        public float AssetsTextW;
        public float ServerTextW;
        public float BaseTextW;
    }

    internal static float MeasureCapabilityBadgesWidth(
        ref BadgeWidthCache cache,
        BitmapFont font,
        ModPackEmblemKind kind,
        bool hasAssets,
        bool hasConfig,
        bool hasScripts,
        string? warnBadge,
        float scale = UiMetrics.CaptionScale,
        float badgePad = 14f)
    {
        int localeVer = GameText.Current.Version;
        if (!ReferenceEquals(cache.Font, font) || cache.Scale != scale || cache.Locale != localeVer)
        {
            cache.Font = font;
            cache.Scale = scale;
            cache.Locale = localeVer;
            cache.ScriptsTextW = font.MeasureString(GameText.Get("settings.mods_badge_scripts"), TextLayoutOptions.Default, scale).Width;
            cache.ConfigTextW = font.MeasureString(GameText.Get("settings.mods_badge_config"), TextLayoutOptions.Default, scale).Width;
            cache.AssetsTextW = font.MeasureString(GameText.Get("settings.mods_badge_assets"), TextLayoutOptions.Default, scale).Width;
            cache.ServerTextW = font.MeasureString(GameText.Get("settings.mods_badge_server"), TextLayoutOptions.Default, scale).Width;
            cache.BaseTextW = font.MeasureString(GameText.Get("settings.mods_badge_base"), TextLayoutOptions.Default, scale).Width;
        }

        if (kind != ModPackEmblemKind.Local)
        {
            return (kind == ModPackEmblemKind.ServerSynced ? cache.ServerTextW : cache.BaseTextW) + badgePad;
        }

        float total = 0f;
        if (hasScripts)
        {
            total += cache.ScriptsTextW + badgePad;
        }

        if (hasConfig)
        {
            total += cache.ConfigTextW + badgePad;
        }

        if (hasAssets)
        {
            total += cache.AssetsTextW + badgePad;
        }

        if (!string.IsNullOrEmpty(warnBadge))
        {
            total += font.MeasureString(warnBadge, TextLayoutOptions.Default, scale).Width + badgePad;
        }

        return total;
    }

    private static string GetVersionText(TextCache texts, string version) =>
        texts.Version.Get((version, GameText.Current.Version), static k => GameText.Format("settings.mods_version", new TextArg("version", k.Version)));

    internal static string? ResolveWarnBadge(LocalModListItem item)
    {
        if (!item.IsApiCompatible)
        {
            return GameText.Get("settings.mods_badge_warn_api");
        }

        if (item.MissingDependencies.Count > 0)
        {
            return GameText.Get("settings.mods_badge_warn_deps");
        }

        return null;
    }

    internal static (string Description, bool IsWarning, string? WarnBadge) ResolveDescriptionAndWarn(LocalModListItem item)
    {
        ItemTextCache cached = GetItemTextCache(item);
        return (cached.Description, cached.IsWarning, cached.WarnBadge);
    }

    private static void DrawCustomIconIfPresent(
        SpriteBatch spriteBatch,
        in RectangleF rowRect,
        string? iconPath,
        ModPackIconCache? iconCache,
        IGraphicsDevice? device)
    {
        if (iconCache?.GetOrLoad(device, iconPath) is Texture2D texture)
        {
            RectangleF emblemRect = ComputeEmblemRect(in rowRect);
            RectangleF dest = new(emblemRect.X + 2f, emblemRect.Y + 2f, emblemRect.Width - 4f, emblemRect.Height - 4f);
            spriteBatch.Draw(texture, in dest);
        }
    }

    private static int CountAvailable(SettingsModState modState) =>
        Math.Max(0, modState.LocalMods.Count - modState.EnabledLocalCount);

    private static LocalModListItem? GetAvailableAt(SettingsModState modState, int availableIndex)
    {
        int rawIndex = modState.EnabledLocalCount + availableIndex;
        return rawIndex >= 0 && rawIndex < modState.LocalMods.Count
            ? modState.LocalMods[rawIndex]
            : null;
    }

    private static int CountSelected(SettingsModState modState)
    {
        int serverCount = modState.IsConnectedToServer ? modState.ServerMods.Count : 0;
        return modState.EnabledLocalCount + serverCount + 1;
    }

    private static SelectedEntry GetSelectedAt(SettingsModState modState, int index)
    {
        int enabledCount = modState.EnabledLocalCount;
        if (index < enabledCount)
        {
            LocalModListItem item = modState.LocalMods[index];
            string desc = string.IsNullOrWhiteSpace(item.Description) ? item.Id : item.Description;
            return new SelectedEntry(item.Id, item.Name, item.Version, desc, ModPackEmblemKind.Local, item);
        }

        int serverOffset = index - enabledCount;
        int serverCount = modState.IsConnectedToServer ? modState.ServerMods.Count : 0;
        if (serverOffset < serverCount)
        {
            ServerModSummary srv = modState.ServerMods[serverOffset];
            return new SelectedEntry(
                srv.Id,
                srv.Name,
                srv.Version,
                GameText.Get("settings.mods_server_desc"),
                ModPackEmblemKind.ServerSynced,
                null);
        }

        return new SelectedEntry(
            CarbonDefaultId,
            GameText.Get("settings.mods_default_name"),
            string.Empty,
            GameText.Get("settings.mods_default_desc"),
            ModPackEmblemKind.DefaultCarbon,
            null);
    }

    private static void ClampScroll(SettingsModState modState)
    {
        modState.AvailableScroll = Math.Clamp(modState.AvailableScroll, 0, Math.Max(0, CountAvailable(modState) - VisibleRows));
        modState.SelectedScroll = Math.Clamp(modState.SelectedScroll, 0, Math.Max(0, CountSelected(modState) - VisibleRows));
    }

    private static RectangleF ComputeAvailableListRect(float ox, float oy) =>
        new(ox + LeftColOffset, oy + ListOffsetY, ColW, ListH);

    private static RectangleF ComputeSelectedListRect(float ox, float oy) =>
        new(ox + RightColOffset, oy + ListOffsetY, ColW, ListH);

    internal static RectangleF ComputeAvailableRowRect(float ox, float oy, int slot) =>
        new(ox + LeftColOffset + 7f, oy + ListOffsetY + RowPadY + (slot * (RowHeight + RowGap)), ColW - 22f, RowHeight);

    private static RectangleF ComputeSelectedRowRect(float ox, float oy, int slot) =>
        new(ox + RightColOffset + 7f, oy + ListOffsetY + RowPadY + (slot * (RowHeight + RowGap)), ColW - 22f, RowHeight);

    private static RectangleF ComputeEmblemRect(in RectangleF rowRect) =>
        new(rowRect.X + 8f, rowRect.Y + ((rowRect.Height - EmblemSize) * 0.5f), EmblemSize, EmblemSize);

    private readonly record struct SelectedEntry(
        string Id,
        string Name,
        string Version,
        string Description,
        ModPackEmblemKind Kind,
        LocalModListItem? LocalItem);
}

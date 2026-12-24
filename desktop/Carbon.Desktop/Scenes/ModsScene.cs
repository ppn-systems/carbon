// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Numerics;
using Carbon.Configuration.Modding;
using Carbon.Configuration.Modding.Assets;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Hud.Settings;
using Carbon.Desktop.Menu;
using Carbon.Desktop.Ui.Menu;
using Carbon.Desktop.Ui.Menu.Widgets;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Graphics.OpenGL.Abstractions;
using Carbon.Graphics.OpenGL.Textures;
using Carbon.Graphics.Scenes.Base;
using Carbon.Graphics.Scenes.Director;
using Carbon.Graphics.Windowing.Input;
using Silk.NET.Input;

namespace Carbon.Desktop.Scenes;

/// <summary>
/// Full-screen Minecraft-style 2-column Mods &amp; Resource Packs manager accessible from the Options Hub
/// (<see cref="MenuSettingsScene"/>) using Carbon's 3-band layout (ADR-071).
/// </summary>
internal sealed class ModsScene : MenuScene
{
    private const int VisibleRows = 5;
    private const float RowHeight = 80f;
    private const float RowGap = 4f;
    private const float RowPadY = 7f;
    private const float EmblemSize = 56f;
    private const string CarbonDefaultId = "carbon_default";

    private static readonly ColorRgba s_selectedRowFill = new(27, 36, 52, 245);
    private static readonly ColorRgba s_lockedRowFill = new(15, 21, 32, 236);
    private static readonly ColorRgba s_selectedBrassWash = new(212, 186, 130, 18);
    private static readonly ColorRgba s_headerStripFill = new(14, 19, 29, 232);
    private static readonly ColorRgba s_serverPillFill = new(18, 66, 76, 232);
    private static readonly ColorRgba s_serverPillBorder = new(78, 178, 186, 232);
    private static readonly ColorRgba s_basePillFill = new(60, 50, 28, 232);
    private static readonly ColorRgba s_basePillBorder = new(178, 146, 76, 232);
    private static readonly ColorRgba s_warnBorder = new(214, 142, 56, 235);
    private static readonly ColorRgba s_warnTextColor = new(250, 198, 108, 255);

    private readonly Func<GameScene> _back;
    private readonly SettingsModState _modState = new();
    private readonly ModPackIconCache _iconCache = new();
    private SettingsModsPage.BadgeWidthCache _badgeWidthCache;
    private IGraphicsDevice? _device;

    private readonly List<LocalModListItem> _availableView = [];
    private readonly List<SelectedPackEntry> _selectedView = [];
    private readonly CachedText _availHeaderText = new();
    private readonly CachedText _selHeaderText = new();
    private readonly CachedText _searchEmptyText = new();
    private readonly CachedText[] _availVersionTexts = CachedText.CreateArray(VisibleRows);
    private readonly CachedText[] _selVersionTexts = CachedText.CreateArray(VisibleRows);

    private readonly MenuTextField _searchField = new(
        string.Empty,
        GameText.Get("settings.mods_search_hint"),
        string.Empty,
        isPassword: false,
        maxLength: 48);

    private readonly MenuButton _openFolderButton = new(GameText.Get("settings.mods_open_folder"), MenuButtonStyle.NeutralSlate);
    private readonly MenuButton _refreshButton = new(GameText.Get("settings.mods_refresh"), MenuButtonStyle.SecondaryEmerald);
    private readonly MenuButton _doneButton = new(GameText.Get("settings.done"), MenuButtonStyle.PrimaryGold);

    private RectangleF _availableHeaderRect;
    private RectangleF _selectedHeaderRect;
    private RectangleF _availableListRect;
    private RectangleF _selectedListRect;
    private RectangleF _availableScrollTrack;
    private RectangleF _availableScrollThumb;
    private RectangleF _selectedScrollTrack;
    private RectangleF _selectedScrollThumb;

    private string? _focusedAvailableId;
    private string? _focusedSelectedId;
    private string? _lastClickedId;
    private float _lastClickTime = -10f;
    private float _elapsed;
    private Vector2 _lastMousePos = new(-1000f, -1000f);
    private string? _lastSearchQuery;
    private int _lastLocaleVersion = -1;

    public ModsScene(MenuFlow flow, Func<GameScene>? back = null, UiSettings? settings = null)
        : base(nameof(ModsScene), flow, "mods")
    {
        _back = back ?? (() => new MenuSettingsScene(this.Flow, settings));
        _searchField.IsFocused = true;
        this.AttachSounds(_openFolderButton, _refreshButton, _doneButton);
        this.ReloadMods();
        this.ShowLeftOut();
    }

    /// <summary>Gets current visible item count in Available (for unit testing).</summary>
    internal int AvailableCount => _availableView.Count;

    /// <summary>Gets current visible item count in Selected (for unit testing).</summary>
    internal int SelectedCount => _selectedView.Count;

    internal RectangleF DoneButtonBounds => _doneButton.Bounds;

    /// <inheritdoc/>
    public override void Load(SceneContext context)
    {
        base.Load(context);
        _device = context.Device;
    }

    /// <summary>Computes the emblem rectangle for visible slot <paramref name="slot"/> in Available (for tests).</summary>
    internal RectangleF GetAvailableEmblemRect(int slot) =>
        ComputeEmblemRect(this.ComputeAvailableRowRect(slot));

    protected override bool ShowCardWindow => false;

    protected override bool ShowGlobalTitle => false;

    protected override bool UseFullWidthBandLayout => true;

    protected override float BandTop => 104f;

    protected override float BandBottom(int canvasHeight) => canvasHeight - 104f;

    protected override string Header => GameText.Get("settings.mods_title");

    /// <inheritdoc/>
    protected override RectangleF Layout(int width, int height)
    {
        float sideMargin = MathF.Max(64f, (width - 1060f) * 0.5f);
        float totalW = width - (sideMargin * 2f);
        float colGap = 28f;
        float colW = (totalW - colGap) * 0.5f;
        float leftX = sideMargin;
        float rightX = sideMargin + colW + colGap;

        float searchW = MathF.Min(460f, totalW * 0.55f);
        _searchField.Bounds = new RectangleF((width - searchW) * 0.5f, 54f, searchW, 34f);

        float bandTop = this.BandTop;
        float bandBottom = this.BandBottom(height);

        _availableHeaderRect = new RectangleF(leftX, bandTop + 12f, colW, 32f);
        _selectedHeaderRect = new RectangleF(rightX, bandTop + 12f, colW, 32f);

        float listTop = bandTop + 50f;
        float listBottom = bandBottom - 28f;
        float listH = listBottom - listTop;

        _availableListRect = new RectangleF(leftX, listTop, colW, listH);
        _selectedListRect = new RectangleF(rightX, listTop, colW, listH);

        MenuListScrollbar.ComputeGeometry(
            _availableListRect.Right - 10f,
            _availableListRect.Y + 8f,
            _availableListRect.Height - 16f,
            _availableView.Count,
            VisibleRows,
            _modState.AvailableScroll,
            out _availableScrollTrack,
            out _availableScrollThumb);

        MenuListScrollbar.ComputeGeometry(
            _selectedListRect.Right - 10f,
            _selectedListRect.Y + 8f,
            _selectedListRect.Height - 16f,
            _selectedView.Count,
            VisibleRows,
            _modState.SelectedScroll,
            out _selectedScrollTrack,
            out _selectedScrollThumb);

        float btnY = bandBottom + 24f;
        float btnH = 40f;
        float openW = 228f;
        float refreshW = 148f;
        float doneW = 236f;

        _openFolderButton.Bounds = new RectangleF(leftX, btnY, openW, btnH);
        _refreshButton.Bounds = new RectangleF(leftX + openW + 12f, btnY, refreshW, btnH);
        _doneButton.Bounds = new RectangleF(sideMargin + totalW - doneW, btnY, doneW, btnH);

        return new RectangleF(sideMargin, 14f, totalW, btnY + btnH - 14f);
    }

    /// <inheritdoc/>
    protected override void UpdateMenu(SceneContext context, float dt)
    {
        _elapsed += dt;
        KeyboardSnapshot kb = context.Input.Keyboard;
        MouseSnapshot mouse = context.Input.Mouse;
        Vector2 mousePos = this.PointerPosition(in mouse);
        _lastMousePos = mousePos;
        bool leftDown = mouse.IsButtonDown(MouseButton.Left);
        bool leftPressed = mouse.IsButtonPressed(MouseButton.Left);

        _searchField.Update(dt, mousePos, leftPressed);
        if (leftPressed)
        {
            _searchField.IsFocused = _searchField.Bounds.Contains(mousePos);
        }

        if (_searchField.Text != _lastSearchQuery || GameText.Current.Version != _lastLocaleVersion)
        {
            this.RebuildFilteredViews();
        }
        this.ClampScrolls();

        if (MathF.Abs(mouse.ScrollDelta.Y) > 0.01f)
        {
            if (_selectedListRect.Contains(mousePos))
            {
                _modState.SelectedScroll = MenuListScrollbar.StepWheel(
                    mouse.ScrollDelta.Y,
                    _selectedView.Count,
                    VisibleRows,
                    _modState.SelectedScroll);
            }
            else if (_availableListRect.Contains(mousePos))
            {
                _modState.AvailableScroll = MenuListScrollbar.StepWheel(
                    mouse.ScrollDelta.Y,
                    _availableView.Count,
                    VisibleRows,
                    _modState.AvailableScroll);
            }
        }

        if (_openFolderButton.Update(mousePos, leftDown, leftPressed, dt))
        {
            this.OpenPackFolder();
            return;
        }

        if (_refreshButton.Update(mousePos, leftDown, leftPressed, dt))
        {
            this.RefreshMods();
            return;
        }

        if (_doneButton.Update(mousePos, leftDown, leftPressed, dt) || kb.IsKeyPressed(Key.Escape))
        {
            this.PersistAndReturn(context);
            return;
        }

        if (kb.IsKeyPressed(Key.Enter) && !_searchField.IsFocused)
        {
            this.PersistAndReturn(context);
            return;
        }

        if (leftPressed)
        {
            this.HandleListClick(mousePos);
        }
    }

    /// <inheritdoc/>
    protected override void OnCharacter(char ch)
    {
        if (_searchField.IsFocused && _searchField.AppendChar(ch))
        {
            _modState.AvailableScroll = 0;
            _modState.SelectedScroll = 0;
            this.RebuildFilteredViews();
        }
    }

    /// <inheritdoc/>
    protected override void OnBackspace()
    {
        if (_searchField.IsFocused)
        {
            _searchField.Backspace();
            _modState.AvailableScroll = 0;
            _modState.SelectedScroll = 0;
            this.RebuildFilteredViews();
        }
    }

    /// <inheritdoc/>
    protected override void DrawSkins(SpriteBatch spriteBatch, NineSliceUiSkin skin)
    {
        _searchField.DrawSkin(spriteBatch, skin);

        skin.DrawInset(spriteBatch, in _availableHeaderRect, s_headerStripFill, UiPalette.BorderSubtle);
        skin.DrawInset(spriteBatch, in _selectedHeaderRect, s_headerStripFill, UiPalette.BorderSubtle);

        skin.DrawInset(spriteBatch, in _availableListRect, UiPalette.SlotFill, UiPalette.BorderSubtle);
        skin.DrawInset(spriteBatch, in _selectedListRect, UiPalette.SlotFill, UiPalette.BorderSubtle);

        Vector2 mousePos = _lastMousePos;

        // Draw all UiSkin buttons before custom mod icons so SpriteBatch does not alternate atlas textures per row.
        int availVisible = Math.Min(VisibleRows, _availableView.Count - _modState.AvailableScroll);
        for (int slot = 0; slot < availVisible; slot++)
        {
            LocalModListItem item = _availableView[_modState.AvailableScroll + slot];
            RectangleF rowRect = this.ComputeAvailableRowRect(slot);
            bool hovered = rowRect.Contains(mousePos);
            bool selected = string.Equals(item.Id, _focusedAvailableId, StringComparison.Ordinal);
            ColorRgba fill = (hovered || selected) ? s_selectedRowFill : UiPalette.CardFill;
            ColorRgba border = selected
                ? UiPalette.BorderActive
                : (item.HasWarning ? s_warnBorder : (hovered ? MenuPalette.HoverBorder : UiPalette.BorderSubtle));
            skin.DrawButton(spriteBatch, in rowRect, fill, border);
        }

        int selVisible = Math.Min(VisibleRows, _selectedView.Count - _modState.SelectedScroll);
        for (int slot = 0; slot < selVisible; slot++)
        {
            SelectedPackEntry entry = _selectedView[_modState.SelectedScroll + slot];
            RectangleF rowRect = this.ComputeSelectedRowRect(slot);
            bool locked = entry.Kind != ModPackEmblemKind.Local;
            bool hovered = rowRect.Contains(mousePos);
            bool selected = !locked && string.Equals(entry.Id, _focusedSelectedId, StringComparison.Ordinal);
            bool hasWarning = entry.LocalItem is { HasWarning: true };
            ColorRgba fill = locked
                ? s_lockedRowFill
                : ((hovered || selected) ? s_selectedRowFill : UiPalette.CardFill);
            ColorRgba border = selected
                ? UiPalette.BorderActive
                : (hasWarning ? s_warnBorder : (!locked && hovered ? MenuPalette.HoverBorder : UiPalette.BorderSubtle));
            skin.DrawButton(spriteBatch, in rowRect, fill, border);
        }

        _openFolderButton.DrawSkin(spriteBatch, skin);
        _refreshButton.DrawSkin(spriteBatch, skin);
        _doneButton.DrawSkin(spriteBatch, skin);

        for (int slot = 0; slot < availVisible; slot++)
        {
            LocalModListItem item = _availableView[_modState.AvailableScroll + slot];
            this.DrawCustomIconIfPresent(spriteBatch, this.ComputeAvailableRowRect(slot), item.IconPath);
        }

        for (int slot = 0; slot < selVisible; slot++)
        {
            SelectedPackEntry entry = _selectedView[_modState.SelectedScroll + slot];
            if (entry.Kind == ModPackEmblemKind.Local && entry.LocalItem is not null)
            {
                this.DrawCustomIconIfPresent(spriteBatch, this.ComputeSelectedRowRect(slot), entry.LocalItem.IconPath);
            }
        }
    }

    /// <inheritdoc/>
    protected override void DrawGeometry(GeometryBatch geometry, BitmapFont font)
    {
        _searchField.DrawCursorGeometry(geometry, font);

        Vector2 mousePos = _lastMousePos;

        this.DrawAvailableGeometry(geometry, font, mousePos);
        this.DrawSelectedGeometry(geometry, font, mousePos);

        if (_availableScrollTrack.Width > 0f)
        {
            geometry.FillRectangle(in _availableScrollTrack, UiPalette.BarTrack);
            geometry.FillRectangle(in _availableScrollThumb, UiPalette.BorderActive);
        }

        if (_selectedScrollTrack.Width > 0f)
        {
            geometry.FillRectangle(in _selectedScrollTrack, UiPalette.BarTrack);
            geometry.FillRectangle(in _selectedScrollThumb, UiPalette.BorderActive);
        }

        _openFolderButton.DrawOverlay(geometry);
        _refreshButton.DrawOverlay(geometry);
        _doneButton.DrawOverlay(geometry);
    }

    /// <inheritdoc/>
    protected override void DrawTexts(SpriteBatch spriteBatch, BitmapFont font)
    {
        _searchField.DrawText(spriteBatch, font);
        ColorRgba black = UiPalette.TextOutline;

        string availHeader = _availHeaderText.Format(
            "settings.mods_available_header",
            new TextArg("count", _availableView.Count));
        string selHeader = _selHeaderText.Format(
            "settings.mods_selected_header",
            new TextArg("count", _selectedView.Count));

        NineSliceUiSkin.DrawCenteredText(spriteBatch, font, availHeader, in _availableHeaderRect, UiPalette.TextWarm, black, 0.98f);
        NineSliceUiSkin.DrawCenteredText(spriteBatch, font, selHeader, in _selectedHeaderRect, UiPalette.TextWarm, black, 0.98f);

        this.DrawAvailableTexts(spriteBatch, font, black);
        this.DrawSelectedTexts(spriteBatch, font, black);

        _openFolderButton.DrawText(spriteBatch, font);
        _refreshButton.DrawText(spriteBatch, font);
        _doneButton.DrawText(spriteBatch, font);
    }

    private void DrawAvailableGeometry(GeometryBatch geometry, BitmapFont font, Vector2 mousePos)
    {
        int availVisible = Math.Min(VisibleRows, _availableView.Count - _modState.AvailableScroll);
        for (int slot = 0; slot < availVisible; slot++)
        {
            LocalModListItem item = _availableView[_modState.AvailableScroll + slot];
            RectangleF rowRect = this.ComputeAvailableRowRect(slot);
            bool hovered = rowRect.Contains(mousePos);
            bool focused = string.Equals(item.Id, _focusedAvailableId, StringComparison.Ordinal);

            if (focused)
            {
                RectangleF wash = new(rowRect.X + 4f, rowRect.Y + 4f, rowRect.Width - 8f, rowRect.Height - 8f);
                geometry.FillRectangle(in wash, s_selectedBrassWash);
            }

            RectangleF emblemRect = ComputeEmblemRect(in rowRect);
            if (_iconCache.GetOrLoad(_device, item.IconPath) is not null)
            {
                ModPackEmblemRenderer.DrawEmblemFrame(geometry, in emblemRect, hovered || focused);
            }
            else
            {
                ModPackEmblemRenderer.DrawEmblem(geometry, in emblemRect, item.Id, ModPackEmblemKind.Local, hovered || focused);
            }

            if (hovered || focused)
            {
                ModPackEmblemRenderer.DrawAvailableOverlay(geometry, in emblemRect, emblemRect.Contains(mousePos));
            }

            SettingsModsPage.DrawCapabilityPillsGeometry(
                geometry,
                font,
                in rowRect,
                item.HasAssets,
                item.HasConfig,
                item.HasScripts,
                SettingsModsPage.ResolveWarnBadge(item),
                rightInset: 14f,
                bottomOffset: 27f,
                pillHeight: 18f,
                pillPad: 12f,
                pillGap: 6f,
                scale: 0.78f);
        }
    }

    private void DrawSelectedGeometry(GeometryBatch geometry, BitmapFont font, Vector2 mousePos)
    {
        int selVisible = Math.Min(VisibleRows, _selectedView.Count - _modState.SelectedScroll);
        for (int slot = 0; slot < selVisible; slot++)
        {
            SelectedPackEntry entry = _selectedView[_modState.SelectedScroll + slot];
            RectangleF rowRect = this.ComputeSelectedRowRect(slot);
            bool locked = entry.Kind != ModPackEmblemKind.Local;
            bool hovered = rowRect.Contains(mousePos);
            bool focused = !locked && string.Equals(entry.Id, _focusedSelectedId, StringComparison.Ordinal);

            if (focused)
            {
                RectangleF wash = new(rowRect.X + 4f, rowRect.Y + 4f, rowRect.Width - 8f, rowRect.Height - 8f);
                geometry.FillRectangle(in wash, s_selectedBrassWash);
            }

            RectangleF emblemRect = ComputeEmblemRect(in rowRect);
            if (entry.Kind == ModPackEmblemKind.Local && _iconCache.GetOrLoad(_device, entry.LocalItem?.IconPath) is not null)
            {
                ModPackEmblemRenderer.DrawEmblemFrame(geometry, in emblemRect, hovered || focused);
            }
            else
            {
                ModPackEmblemRenderer.DrawEmblem(geometry, in emblemRect, entry.Id, entry.Kind, !locked && (hovered || focused));
            }

            if (!locked && (hovered || focused))
            {
                int localIdx = _modState.IndexOfLocal(entry.Id);
                bool canUp = localIdx > 0;
                bool canDown = localIdx >= 0 && (localIdx + 1) < _modState.EnabledLocalCount;
                SelectedEmblemAction hoverAction = ModPackEmblemRenderer.HitTestSelectedEmblem(in emblemRect, mousePos, canUp, canDown);
                ModPackEmblemRenderer.DrawSelectedOverlay(geometry, in emblemRect, canUp, canDown, hoverAction);
            }

            if (locked)
            {
                RectangleF lockRect = new(rowRect.Right - 28f, rowRect.Y + 12f, 14f, 14f);
                ModPackEmblemRenderer.DrawLockIcon(geometry, in lockRect, UiPalette.TextMuted);

                string badgeText = entry.Kind == ModPackEmblemKind.ServerSynced
                    ? GameText.Get("settings.mods_badge_server")
                    : GameText.Get("settings.mods_badge_base");
                float pillW = font.MeasureString(badgeText, scale: 0.78f).Width + 14f;
                RectangleF pill = new(rowRect.Right - pillW - 14f, rowRect.Bottom - 27f, pillW, 18f);
                ColorRgba fill = entry.Kind == ModPackEmblemKind.ServerSynced ? s_serverPillFill : s_basePillFill;
                ColorRgba border = entry.Kind == ModPackEmblemKind.ServerSynced ? s_serverPillBorder : s_basePillBorder;
                ModPackEmblemRenderer.DrawPill(geometry, in pill, fill, border);
            }
            else if (entry.LocalItem is not null)
            {
                SettingsModsPage.DrawCapabilityPillsGeometry(
                    geometry,
                    font,
                    in rowRect,
                    entry.LocalItem.HasAssets,
                    entry.LocalItem.HasConfig,
                    entry.LocalItem.HasScripts,
                    SettingsModsPage.ResolveWarnBadge(entry.LocalItem),
                    rightInset: 14f,
                    bottomOffset: 27f,
                    pillHeight: 18f,
                    pillPad: 12f,
                    pillGap: 6f,
                    scale: 0.78f);
            }
        }
    }

    private void DrawAvailableTexts(SpriteBatch spriteBatch, BitmapFont font, ColorRgba black)
    {
        if (_availableView.Count == 0)
        {
            string msg = string.IsNullOrWhiteSpace(_searchField.Text)
                ? GameText.Get("settings.mods_available_empty")
                : GameText.Format("settings.mods_search_empty", new TextArg("query", _searchField.Text.Trim()));
            RectangleF emptyRect = new(_availableListRect.X + 18f, _availableListRect.Y + 24f, _availableListRect.Width - 36f, 60f);
            NineSliceUiSkin.DrawCenteredTruncatedText(spriteBatch, font, msg, in emptyRect, emptyRect.Width - 16f, UiPalette.TextMuted, black, 0.90f);
            return;
        }

        int availVisible = Math.Min(VisibleRows, _availableView.Count - _modState.AvailableScroll);
        for (int slot = 0; slot < availVisible; slot++)
        {
            LocalModListItem item = _availableView[_modState.AvailableScroll + slot];
            RectangleF rowRect = this.ComputeAvailableRowRect(slot);
            (string descText, bool descWarn, string? warnBadge) = SettingsModsPage.ResolveDescriptionAndWarn(item);
            this.DrawPackRowTexts(
                spriteBatch,
                font,
                black,
                in rowRect,
                _availVersionTexts[slot],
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

    private void DrawSelectedTexts(SpriteBatch spriteBatch, BitmapFont font, ColorRgba black)
    {
        if (_selectedView.Count == 0)
        {
            string msg = _searchEmptyText.Format("settings.mods_search_empty", new TextArg("query", _searchField.Text.Trim()));
            RectangleF emptyRect = new(_selectedListRect.X + 18f, _selectedListRect.Y + 24f, _selectedListRect.Width - 36f, 60f);
            NineSliceUiSkin.DrawCenteredTruncatedText(spriteBatch, font, msg, in emptyRect, emptyRect.Width - 16f, UiPalette.TextMuted, black, 0.90f);
            return;
        }

        int selVisible = Math.Min(VisibleRows, _selectedView.Count - _modState.SelectedScroll);
        for (int slot = 0; slot < selVisible; slot++)
        {
            SelectedPackEntry entry = _selectedView[_modState.SelectedScroll + slot];
            RectangleF rowRect = this.ComputeSelectedRowRect(slot);
            bool hasAssets = entry.LocalItem?.HasAssets ?? false;
            bool hasConfig = entry.LocalItem?.HasConfig ?? false;
            bool hasScripts = entry.LocalItem?.HasScripts ?? false;
            string descText = entry.Description;
            bool descWarn = false;
            string? warnBadge = null;
            if (entry.LocalItem is not null)
            {
                (descText, descWarn, warnBadge) = SettingsModsPage.ResolveDescriptionAndWarn(entry.LocalItem);
            }

            this.DrawPackRowTexts(
                spriteBatch,
                font,
                black,
                in rowRect,
                _selVersionTexts[slot],
                entry.Name,
                entry.Version,
                descText,
                descWarn,
                warnBadge,
                entry.Kind,
                hasAssets,
                hasConfig,
                hasScripts);
        }
    }

    private void DrawPackRowTexts(
        SpriteBatch spriteBatch,
        BitmapFont font,
        ColorRgba black,
        in RectangleF rowRect,
        CachedText versionCache,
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
        float textX = rowRect.X + EmblemSize + 24f;
        float rightEdge = rowRect.Right - (kind == ModPackEmblemKind.Local ? 14f : 34f);
        string verText = string.IsNullOrWhiteSpace(version)
            ? string.Empty
            : versionCache.Format("settings.mods_version", new TextArg("version", version));
        float verWidth = string.IsNullOrEmpty(verText) ? 0f : font.MeasureString(verText, scale: 0.82f).Width;

        float nameMaxW = MathF.Max(60f, rightEdge - textX - (verWidth > 0f ? verWidth + 10f : 0f));
        ColorRgba titleColor = kind == ModPackEmblemKind.Local ? UiPalette.TextPrimary : UiPalette.TextWarm;
        NineSliceUiSkin.DrawTruncatedOutlinedString(
            spriteBatch,
            font,
            name,
            new Vector2(textX, rowRect.Y + 12f),
            nameMaxW,
            titleColor,
            black,
            0.96f);

        if (!string.IsNullOrEmpty(verText))
        {
            float nameDrawW = MathF.Min(nameMaxW, font.MeasureString(name, scale: 0.96f).Width);
            NineSliceUiSkin.DrawTruncatedOutlinedString(
                spriteBatch,
                font,
                verText,
                new Vector2(textX + nameDrawW + 8f, rowRect.Y + 14f),
                verWidth + 4f,
                UiPalette.TextMuted,
                black,
                0.82f);
        }

        float badgeSpan = SettingsModsPage.MeasureCapabilityBadgesWidth(ref _badgeWidthCache, font, kind, hasAssets, hasConfig, hasScripts, warnBadge, scale: 0.78f, badgePad: 18f);
        float descMaxW = MathF.Max(60f, rowRect.Right - 14f - badgeSpan - 8f - textX);
        NineSliceUiSkin.DrawTruncatedOutlinedString(
            spriteBatch,
            font,
            description,
            new Vector2(textX, rowRect.Y + 40f),
            descMaxW,
            isWarningDescription ? s_warnTextColor : UiPalette.TextMuted,
            black,
            0.84f);

        if (kind == ModPackEmblemKind.Local)
        {
            SettingsModsPage.DrawCapabilityBadgesText(
                spriteBatch,
                font,
                black,
                in rowRect,
                hasAssets,
                hasConfig,
                hasScripts,
                warnBadge,
                rightInset: 14f,
                bottomOffset: 27f,
                pillHeight: 18f,
                pillPad: 12f,
                pillGap: 6f,
                scale: 0.78f);
        }
        else
        {
            string badgeText = kind == ModPackEmblemKind.ServerSynced
                ? GameText.Get("settings.mods_badge_server")
                : GameText.Get("settings.mods_badge_base");
            float pillW = font.MeasureString(badgeText, scale: 0.78f).Width + 14f;
            RectangleF pill = new(rowRect.Right - pillW - 14f, rowRect.Bottom - 27f, pillW, 18f);
            NineSliceUiSkin.DrawCenteredText(spriteBatch, font, badgeText, in pill, UiPalette.TextPrimary, black, 0.78f);
        }
    }

    private void DrawCustomIconIfPresent(SpriteBatch spriteBatch, in RectangleF rowRect, string? iconPath)
    {
        if (_iconCache.GetOrLoad(_device, iconPath) is Texture2D texture)
        {
            RectangleF emblemRect = ComputeEmblemRect(in rowRect);
            RectangleF dest = new(emblemRect.X + 2f, emblemRect.Y + 2f, emblemRect.Width - 4f, emblemRect.Height - 4f);
            spriteBatch.Draw(texture, in dest);
        }
    }

    private void HandleListClick(Vector2 mousePos)
    {
        int availVisible = Math.Min(VisibleRows, _availableView.Count - _modState.AvailableScroll);
        for (int slot = 0; slot < availVisible; slot++)
        {
            RectangleF rowRect = this.ComputeAvailableRowRect(slot);
            if (!rowRect.Contains(mousePos))
            {
                continue;
            }

            LocalModListItem item = _availableView[_modState.AvailableScroll + slot];
            _focusedAvailableId = item.Id;
            _focusedSelectedId = null;

            RectangleF emblemRect = ComputeEmblemRect(in rowRect);
            bool doubleClicked = string.Equals(_lastClickedId, item.Id, StringComparison.Ordinal) && (_elapsed - _lastClickTime) < 0.35f;
            _lastClickedId = item.Id;
            _lastClickTime = _elapsed;

            if (emblemRect.Contains(mousePos) || doubleClicked)
            {
                if (_modState.EnableLocalById(item.Id))
                {
                    _focusedSelectedId = item.Id;
                    _focusedAvailableId = null;
                    this.PlayClickSound();
                    this.RebuildFilteredViews();
                }
            }

            return;
        }

        int selVisible = Math.Min(VisibleRows, _selectedView.Count - _modState.SelectedScroll);
        for (int slot = 0; slot < selVisible; slot++)
        {
            RectangleF rowRect = this.ComputeSelectedRowRect(slot);
            if (!rowRect.Contains(mousePos))
            {
                continue;
            }

            SelectedPackEntry entry = _selectedView[_modState.SelectedScroll + slot];
            if (entry.Kind != ModPackEmblemKind.Local)
            {
                return;
            }

            _focusedSelectedId = entry.Id;
            _focusedAvailableId = null;

            int localIdx = _modState.IndexOfLocal(entry.Id);
            bool canUp = localIdx > 0;
            bool canDown = localIdx >= 0 && (localIdx + 1) < _modState.EnabledLocalCount;
            RectangleF emblemRect = ComputeEmblemRect(in rowRect);
            SelectedEmblemAction action = ModPackEmblemRenderer.HitTestSelectedEmblem(in emblemRect, mousePos, canUp, canDown);

            bool doubleClicked = string.Equals(_lastClickedId, entry.Id, StringComparison.Ordinal) && (_elapsed - _lastClickTime) < 0.35f;
            _lastClickedId = entry.Id;
            _lastClickTime = _elapsed;

            if (action == SelectedEmblemAction.MoveLeft || (action == SelectedEmblemAction.None && doubleClicked))
            {
                if (_modState.DisableLocalById(entry.Id))
                {
                    _focusedAvailableId = entry.Id;
                    _focusedSelectedId = null;
                    this.PlayClickSound();
                    this.RebuildFilteredViews();
                }
            }
            else if (action == SelectedEmblemAction.MoveUp)
            {
                if (_modState.MovePriorityUpById(entry.Id))
                {
                    this.PlayClickSound();
                    this.RebuildFilteredViews();
                }
            }
            else if (action == SelectedEmblemAction.MoveDown)
            {
                if (_modState.MovePriorityDownById(entry.Id))
                {
                    this.PlayClickSound();
                    this.RebuildFilteredViews();
                }
            }

            return;
        }
    }

    private void PlayClickSound() => this.Flow.Audio?.Click();

    internal void RefreshMods()
    {
        _iconCache.Clear();
        _modState.Refresh(
            this.Flow.Options.ResolveEffectiveModsDirectory(),
            this.Flow.Session.ServerModAssets?.ServerMods ?? [],
            this.Flow.Session.IsConnected);
        this.RebuildFilteredViews();
        this.ShowLeftOut();
    }

    private void ShowLeftOut()
    {
        IReadOnlyList<ModLeftOut> leftOut = _modState.LeftOut;
        if (leftOut.Count == 0)
        {
            this.SetStatus(string.Empty, false);
            return;
        }

        this.SetStatus(Describe(leftOut), true);
    }

    /// <summary>Names the first pack of <paramref name="leftOut"/> and why, and how many more there are.</summary>
    internal static string Describe(IReadOnlyList<ModLeftOut> leftOut)
    {
        string key = leftOut[0].Reason switch
        {
            ModLeftOutReason.NoManifest => "settings.mods_left_out_manifest",
            ModLeftOutReason.DuplicateId => "settings.mods_left_out_duplicate",
            ModLeftOutReason.MissingDependency => "settings.mods_left_out_dependency",
            ModLeftOutReason.DependencyCycle => "settings.mods_left_out_cycle",
            ModLeftOutReason.UnreadableSettings => "settings.mods_left_out_settings",
            ModLeftOutReason.Broken or _ => "settings.mods_left_out_broken",
        };
        string line = GameText.Format(key, new TextArg("pack", leftOut[0].Pack), new TextArg("detail", leftOut[0].Detail));
        if (leftOut.Count > 1)
        {
            line = GameText.Format("settings.mods_left_out_more", new TextArg("line", line), new TextArg("count", leftOut.Count - 1));
        }

        return line;
    }

    private void ReloadMods()
    {
        _iconCache.Clear();
        _modState.Load(
            this.Flow.Options.ResolveEffectiveModsDirectory(),
            this.Flow.Session.ServerModAssets?.ServerMods ?? [],
            this.Flow.Session.IsConnected);
        this.RebuildFilteredViews();
    }

    /// <inheritdoc/>
    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _iconCache.Dispose();
        }

        base.Dispose(disposing);
    }

    private void RebuildFilteredViews()
    {
        _lastSearchQuery = _searchField.Text;
        _lastLocaleVersion = GameText.Current.Version;
        _availableView.Clear();
        _selectedView.Clear();

        string query = _searchField.Text.Trim();
        ReadOnlyCollection<LocalModListItem> allLocal = _modState.LocalMods;

        for (int i = 0; i < allLocal.Count; i++)
        {
            LocalModListItem item = allLocal[i];
            if (!MatchesQuery(query, item.Name, item.Id, item.Description))
            {
                continue;
            }

            if (item.IsEnabled)
            {
                string desc = string.IsNullOrWhiteSpace(item.Description) ? item.Id : item.Description;
                _selectedView.Add(new SelectedPackEntry(item.Id, item.Name, item.Version, desc, ModPackEmblemKind.Local, item));
            }
            else
            {
                _availableView.Add(item);
            }
        }

        if (_modState.IsConnectedToServer)
        {
            string serverDesc = GameText.Get("settings.mods_server_desc");
            for (int i = 0; i < _modState.ServerMods.Count; i++)
            {
                ServerModSummary serverMod = _modState.ServerMods[i];
                if (!MatchesQuery(query, serverMod.Name, serverMod.Id, serverDesc))
                {
                    continue;
                }

                _selectedView.Add(new SelectedPackEntry(
                    serverMod.Id,
                    serverMod.Name,
                    serverMod.Version,
                    serverDesc,
                    ModPackEmblemKind.ServerSynced,
                    null));
            }
        }

        string defaultName = GameText.Get("settings.mods_default_name");
        string defaultDesc = GameText.Get("settings.mods_default_desc");
        if (MatchesQuery(query, defaultName, CarbonDefaultId, defaultDesc))
        {
            _selectedView.Add(new SelectedPackEntry(
                CarbonDefaultId,
                defaultName,
                string.Empty,
                defaultDesc,
                ModPackEmblemKind.DefaultCarbon,
                null));
        }

        this.ClampScrolls();
    }

    private static bool MatchesQuery(string query, string name, string id, string description)
    {
        if (string.IsNullOrEmpty(query))
        {
            return true;
        }

        return name.Contains(query, StringComparison.OrdinalIgnoreCase)
            || id.Contains(query, StringComparison.OrdinalIgnoreCase)
            || description.Contains(query, StringComparison.OrdinalIgnoreCase);
    }

    private void ClampScrolls()
    {
        int maxAvail = Math.Max(0, _availableView.Count - VisibleRows);
        int maxSel = Math.Max(0, _selectedView.Count - VisibleRows);
        _modState.AvailableScroll = Math.Clamp(_modState.AvailableScroll, 0, maxAvail);
        _modState.SelectedScroll = Math.Clamp(_modState.SelectedScroll, 0, maxSel);
    }

    private void OpenPackFolder()
    {
        try
        {
            string? modsDir = this.Flow.Options.ResolveEffectiveModsDirectory();
            if (string.IsNullOrWhiteSpace(modsDir))
            {
                modsDir = Path.Combine(AppContext.BaseDirectory, ModDirectoryLocator.DefaultFolderName);
            }

            _ = Directory.CreateDirectory(modsDir);
            _ = Process.Start(new ProcessStartInfo
            {
                FileName = modsDir,
                UseShellExecute = true,
            });
            this.SetStatus(string.Empty, false);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException or System.ComponentModel.Win32Exception)
        {
            this.SetStatus(GameText.Get("settings.mods_folder_error"), true);
        }
    }

    private void PersistAndReturn(SceneContext context)
    {
        if (_modState.IsDirty)
        {
            if (this.Flow.Options.ResolveEffectiveModsDirectory() is { Length: > 0 } modsDir)
            {
                try
                {
                    ModToggleStore.Save(modsDir, _modState.BuildToggleDocument());
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    // Stays here with what is really saved; Done again leaves.
                    Console.Error.WriteLine($"[Mods] Could not write the pack choices: {ex.Message}");
                    this.ReloadMods();
                    this.SetStatus(GameText.Get("settings.mods_save_failed"), true);
                    return;
                }
            }

            _modState.MarkSaved();
            this.Flow.ReloadLocalModAssets();
        }

        ChangeTo(context, _back);
    }

    private RectangleF ComputeAvailableRowRect(int slot)
        => new(
            _availableListRect.X + 8f,
            _availableListRect.Y + RowPadY + (slot * (RowHeight + RowGap)),
            _availableListRect.Width - 24f,
            RowHeight);

    private RectangleF ComputeSelectedRowRect(int slot)
        => new(
            _selectedListRect.X + 8f,
            _selectedListRect.Y + RowPadY + (slot * (RowHeight + RowGap)),
            _selectedListRect.Width - 24f,
            RowHeight);

    private static RectangleF ComputeEmblemRect(in RectangleF rowRect)
        => new(rowRect.X + 10f, rowRect.Y + ((rowRect.Height - EmblemSize) * 0.5f), EmblemSize, EmblemSize);

    private readonly record struct SelectedPackEntry(
        string Id,
        string Name,
        string Version,
        string Description,
        ModPackEmblemKind Kind,
        LocalModListItem? LocalItem);
}

// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Combat.Statuses;
using Carbon.Combat.Statuses.Config;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.StatusEffects;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Ui.Fonts;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.VectorArt;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Desktop.Abstractions.Configuration;

namespace Carbon.Desktop.Hud.StatusEffects;

/// <summary>
/// Top-right status strip (ADR-029 D10): one vector icon per active effect with a duration ring, the stack count, the level
/// numeral (ADR-036 D6) and a countdown; a hover tooltip; and a details panel (name with level, description, remaining
/// time, level, source, magnitude) opened by a click on an icon and closed by a click elsewhere or Esc. Text comes from
/// the <c>[status_effects]</c> and <c>[status_levels]</c> sections.
/// </summary>
internal sealed class StatusEffectStripWidget
{
    private const int MaxIcons = 12;
    private const float TooltipTextInset = 12f;

    private readonly DerivedTextCache _names = new("status_effects.", ".name");
    private readonly CachedText _tooltip = new();
    private readonly CachedText _tooltipTime = new();
    private readonly StatusLevelLabels _levels = new();
    private readonly StatusEffectIconPainter _icons = new(MaxIcons);
    private readonly StatusEffectDetailsPanel _details;

    public StatusEffectStripWidget() => _details = new StatusEffectDetailsPanel(_names, _levels);

    private int _count;
    private bool _suppressed;
    private int _hovered = -1;
    private RectangleF _tooltipBox;
    private ColorRgba _tooltipAccent;
    private string? _tooltipText;
    /// <summary>Gets the effect id whose details panel is open, or 0.</summary>
    public ushort SelectedEffectId { get; private set; }

    /// <summary>
    /// Gets or sets a value indicating whether the strip is hidden, as while the death screen is up (ADR-031): nothing is
    /// drawn, the panel closes, and clicks pass through to the Respawn button.
    /// </summary>
    public bool IsSuppressed
    {
        get => _suppressed;
        set
        {
            _suppressed = value;
            if (value)
            {
                this.SelectedEffectId = 0;
                _count = 0;
                this.Rows = 0;
                _hovered = -1;
                _tooltipText = null;
            }
        }
    }

    /// <summary>
    /// Gets or sets a value indicating whether the minimap is shown (<see cref="UiSettings.ShowMinimap"/>): the strip sits
    /// under the clock, which moves up to the corner when the minimap is hidden.
    /// </summary>
    public bool ShowMinimap { get; set; } = true;

    /// <summary>Gets or sets how far the column is pushed down for a notice above the minimap (ADR-059).</summary>
    public float ColumnInset { get; set; }

    /// <summary>Gets how many rows the icons prepared this frame fill (0 while none is shown).</summary>
    public int Rows { get; private set; }

    /// <summary>Gets the details panel title prepared this frame (the name with its level, ADR-036 D6).</summary>
    internal string PanelTitle => _details.Title;

    /// <summary>Gets the details panel lines prepared this frame.</summary>
    internal IReadOnlyList<string> PanelLines => _details.Lines;

    /// <summary>Gets a value indicating whether the details panel is open.</summary>
    public bool IsPanelOpen => this.SelectedEffectId != 0;

    /// <summary>
    /// Handles a left click: a click on an icon opens (or toggles) its details; while the panel is open any other click
    /// closes it. Returns whether the click was consumed.
    /// </summary>
    public bool HandleClick(Vector2 mouse, IReadOnlyList<LocalStatusEffect> effects, int viewportWidth)
    {
        ArgumentNullException.ThrowIfNull(effects);
        if (_suppressed)
        {
            return false;
        }

        int hit = StatusEffectStripLayout.HitTest(mouse, Math.Min(effects.Count, Math.Min(MaxIcons, StatusEffectStripLayout.Capacity(viewportWidth))), viewportWidth, this.ShowMinimap, this.ColumnInset);
        if (hit >= 0)
        {
            ushort id = effects[hit].EffectId;
            this.SelectedEffectId = this.SelectedEffectId == id ? (ushort)0 : id;
            return true;
        }

        if (!this.IsPanelOpen)
        {
            return false;
        }

        bool insidePanel = _details.Bounds.Contains(mouse);
        if (!insidePanel)
        {
            this.SelectedEffectId = 0;
        }

        return true;
    }

    /// <summary>Gets whether <paramref name="mouse"/> is over an icon or the open panel (no state change).</summary>
    public bool IsOver(Vector2 mouse, IReadOnlyList<LocalStatusEffect> effects, int viewportWidth)
    {
        ArgumentNullException.ThrowIfNull(effects);
        return !_suppressed && (StatusEffectStripLayout.HitTest(mouse, Math.Min(effects.Count, Math.Min(MaxIcons, StatusEffectStripLayout.Capacity(viewportWidth))), viewportWidth, this.ShowMinimap, this.ColumnInset) >= 0 ||
            (this.IsPanelOpen && _details.Bounds.Contains(mouse)));
    }

    /// <summary>Closes the details panel; returns whether it was open (Esc priority chain).</summary>
    public bool Close()
    {
        bool wasOpen = this.IsPanelOpen;
        this.SelectedEffectId = 0;
        return wasOpen;
    }

    /// <summary>Opens the details of <paramref name="effectId"/> (screenshot previews).</summary>
    public void Open(ushort effectId) => this.SelectedEffectId = effectId;

    /// <summary>Computes hover, panel text and panel size for this frame. Call before the three draw passes.</summary>
    public void Prepare(IWorldCombatView world, BitmapFont font, Vector2? mouse, int viewportWidth)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(font);
        if (_suppressed)
        {
            return;
        }

        IReadOnlyList<LocalStatusEffect> effects = world.LocalStatusEffects;
        _count = Math.Min(effects.Count, Math.Min(MaxIcons, StatusEffectStripLayout.Capacity(viewportWidth)));
        this.Rows = StatusEffectStripLayout.Rows(_count, viewportWidth);
        _hovered = mouse is Vector2 m ? StatusEffectStripLayout.HitTest(m, _count, viewportWidth, this.ShowMinimap, this.ColumnInset) : -1;
        _details.Clear();
        this.PrepareTooltip(world, font, effects, viewportWidth);
        if (!this.IsPanelOpen)
        {
            return;
        }

        int selected = this.IndexOf(effects, this.SelectedEffectId);
        if (selected < 0 || !world.StatusEffectDefinitions.TryGet(this.SelectedEffectId, out StatusEffectDefinition def))
        {
            this.SelectedEffectId = 0; // The effect ended (or is unknown): the panel closes with it.
            return;
        }

        _details.Prepare(world, font, def, effects[selected], viewportWidth, this.ShowMinimap, this.ColumnInset);
    }

    public void DrawSkin(SpriteBatch spriteBatch, NineSliceUiSkin skin, IWorldCombatView world, int viewportWidth)
    {
        ArgumentNullException.ThrowIfNull(skin);
        ArgumentNullException.ThrowIfNull(world);
        IReadOnlyList<LocalStatusEffect> effects = world.LocalStatusEffects;
        StatusEffectCatalog catalog = world.StatusEffectDefinitions;
        int count = Math.Min(_count, effects.Count);
        for (int i = 0; i < count; i++)
        {
            RectangleF rect = StatusEffectStripLayout.Icon(i, viewportWidth, this.ShowMinimap, this.ColumnInset);
            bool buff = catalog.TryGet(effects[i].EffectId, out StatusEffectDefinition def) && def.Category == StatusCategory.Buff;
            StatusEffectIconPainter.DrawSkin(spriteBatch, skin, in rect, buff);
        }

        if (this.IsPanelOpen)
        {
            _details.DrawSkin(spriteBatch, skin);
        }
        else if (_tooltipText is not null)
        {
            skin.DrawInset(spriteBatch, _tooltipBox, UiPalette.WindowFill, UiPalette.BorderOuter);
        }
    }

    public void DrawGeometry(GeometryBatch batch, IWorldCombatView world, IVectorArtLibrary? art, int viewportWidth)
    {
        ArgumentNullException.ThrowIfNull(batch);
        ArgumentNullException.ThrowIfNull(world);
        IReadOnlyList<LocalStatusEffect> effects = world.LocalStatusEffects;
        StatusEffectCatalog catalog = world.StatusEffectDefinitions;
        int count = Math.Min(_count, effects.Count);
        for (int i = 0; i < count; i++)
        {
            RectangleF rect = StatusEffectStripLayout.Icon(i, viewportWidth, this.ShowMinimap, this.ColumnInset);
            bool marked = i == _hovered || effects[i].EffectId == this.SelectedEffectId;
            StatusEffectIconPainter.DrawGeometry(batch, catalog, art, effects[i], in rect, marked);
        }

        if (!this.IsPanelOpen && _tooltipText is not null)
        {
            batch.FillRectangle(new RectangleF(_tooltipBox.X + 3f, _tooltipBox.Y + 4f, 3f, _tooltipBox.Height - 8f), _tooltipAccent);
        }
    }

    public void DrawText(SpriteBatch spriteBatch, GameFontSet fonts, IWorldCombatView world, int viewportWidth)
    {
        ArgumentNullException.ThrowIfNull(fonts);
        ArgumentNullException.ThrowIfNull(world);
        BitmapFont numericFont = fonts.Numeric;
        BitmapFont uiFont = fonts.Ui;
        BitmapFont captionFont = fonts.NumericCaption;
        IReadOnlyList<LocalStatusEffect> effects = world.LocalStatusEffects;
        StatusEffectCatalog catalog = world.StatusEffectDefinitions;
        ColorRgba outline = UiPalette.TextOutline;
        int count = Math.Min(_count, effects.Count);
        for (int i = 0; i < count; i++)
        {
            RectangleF rect = StatusEffectStripLayout.Icon(i, viewportWidth, this.ShowMinimap, this.ColumnInset);
            LocalStatusEffect effect = effects[i];
            _icons.DrawText(spriteBatch, captionFont, in effect, this.IconNumeral(in effect), in rect, i);
        }

        if (!this.IsPanelOpen && _tooltipText is not null)
        {
            spriteBatch.DrawOutlinedString(numericFont, _tooltipText, new Vector2(_tooltipBox.X + TooltipTextInset, _tooltipBox.Y + 5f), UiPalette.TextPrimary, outline, 1, 1f);
        }

        if (this.IsPanelOpen && catalog.TryGet(this.SelectedEffectId, out StatusEffectDefinition def))
        {
            _details.DrawText(spriteBatch, uiFont, numericFont, def);
        }
    }

    /// <summary>Gets the level numeral drawn on an icon (bottom right), or <see langword="null"/> for level I.</summary>
    internal string? IconNumeral(in LocalStatusEffect effect) => _levels.IconNumeral(effect.Level);

    private int IndexOf(IReadOnlyList<LocalStatusEffect> effects, ushort effectId)
    {
        for (int i = 0; i < _count && i < effects.Count; i++)
        {
            if (effects[i].EffectId == effectId)
            {
                return i;
            }
        }

        return -1;
    }

    /// <summary>
    /// Lays out the hover tooltip in a backed box to the left of the strip (see
    /// <see cref="StatusEffectStripLayout.Tooltip"/>).
    /// </summary>
    private void PrepareTooltip(IWorldCombatView world, BitmapFont font, IReadOnlyList<LocalStatusEffect> effects, int viewportWidth)
    {
        _tooltipText = null;
        if (_hovered < 0 || _hovered >= effects.Count || this.IsPanelOpen ||
            !world.StatusEffectDefinitions.TryGet(effects[_hovered].EffectId, out StatusEffectDefinition def))
        {
            return;
        }

        LocalStatusEffect effect = effects[_hovered];
        string name = _levels.NameWithLevel(_names.Text(def.Key, def.Key), effect.Level);
        _tooltipText = effect.IsTimed
            ? _tooltip.Format("status_effects.tooltip", new TextArg("name", name), new TextArg("time", DurationTextFormatter.Format(_tooltipTime, effect.RemainingSeconds)))
            : _tooltip.Format("status_effects.tooltip_untimed", new TextArg("name", name));
        _tooltipAccent = def.Category == StatusCategory.Buff ? StatusEffectIconPainter.BuffColor : StatusEffectIconPainter.DebuffColor;
        float width = font.MeasureString(_tooltipText, TextLayoutOptions.Default, 1f).Width + TooltipTextInset + UiMetrics.Space2;
        _tooltipBox = StatusEffectStripLayout.Tooltip(width, _hovered, viewportWidth, this.ShowMinimap, this.ColumnInset);
    }
}

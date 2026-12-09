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
using Carbon.Desktop.VectorArt.Rendering;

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
    private const float PanelPadding = 12f;
    private const float LineHeight = 18f;
    private const float CountdownPlateHeight = 12f;
    private const float TooltipTextInset = 12f;

    private static readonly ColorRgba s_debuffFrame = new(220, 80, 70, 255);
    private static readonly ColorRgba s_buffFrame = new(110, 200, 120, 255);
    private static readonly ColorRgba s_ring = new(250, 230, 160, 235);
    private static readonly Vector2[] s_ringPoints = BuildRingPoints(28);

    private readonly DerivedTextCache _names = new("status_effects.", ".name");
    private readonly DerivedTextCache _descriptions = new("status_effects.", ".desc");
    private readonly CachedText[] _countdowns = CreateTexts(MaxIcons);
    private readonly CachedText _tooltip = new();
    private readonly CachedText _tooltipTime = new();
    private readonly CachedText _remaining = new();
    private readonly CachedText _remainingTime = new();
    private readonly CachedText _stacks = new();
    private readonly CachedText _source = new();
    private readonly CachedText _magnitude = new();
    private readonly CachedText _interval = new();
    private readonly StatusLevelLabels _levels = new();
    private readonly List<string> _panelLines = new(7);

    private int _count;
    private bool _suppressed;
    private int _hovered = -1;
    private RectangleF _panel;
    private RectangleF _tooltipBox;
    private ColorRgba _tooltipAccent;
    private string? _tooltipText;
    private string _panelTitle = string.Empty;
    private float _descriptionHeight;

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
    internal string PanelTitle => _panelTitle;

    /// <summary>Gets the details panel lines prepared this frame.</summary>
    internal IReadOnlyList<string> PanelLines => _panelLines;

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

        bool insidePanel = _panel.Contains(mouse);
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
            (this.IsPanelOpen && _panel.Contains(mouse)));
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
        _panelLines.Clear();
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

        LocalStatusEffect effect = effects[selected];
        _panelLines.Add(effect.IsTimed
            ? _remaining.Format("status_effects.remaining", new TextArg("time", DurationTextFormatter.Format(_remainingTime, effect.RemainingSeconds)))
            : GameText.Get("status_effects.while_active"));
        if (def.MaxLevel > 1 || effect.Level > 1)
        {
            _panelLines.Add(_levels.PanelLine(effect.Level));
        }

        if (def.MaxStacks > 1)
        {
            _panelLines.Add(_stacks.Format("status_effects.stacks", new TextArg("count", effect.Stacks)));
        }

        _panelLines.Add(_source.Format("status_effects.source", new TextArg("source", ResolveSource(world, effect))));
        if (this.FormatMagnitude(def, effect) is { } magnitude)
        {
            _panelLines.Add(magnitude);
        }

        _panelTitle = _levels.NameWithLevel(_names.Text(def.Key, def.Key), effect.Level);
        string description = _descriptions.Text(def.Key, def.Key);
        float textWidth = StatusEffectStripLayout.PanelWidth - (PanelPadding * 2f);
        _descriptionHeight = font.MeasureString(description, new TextLayoutOptions(textWidth, wordWrap: true), 1f).Height;
        float height = (PanelPadding * 2f) + 24f + _descriptionHeight + 8f + ((_panelLines.Count + 1) * LineHeight) + 6f;
        _panel = StatusEffectStripLayout.Panel(height, viewportWidth, this.ShowMinimap, this.ColumnInset);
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
            skin.DrawInset(spriteBatch, rect, UiPalette.WindowFill, buff ? s_buffFrame : s_debuffFrame);
        }

        if (this.IsPanelOpen)
        {
            skin.DrawCard(spriteBatch, _panel, UiPalette.BorderOuter, bodyAlpha: 240);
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
            Vector2 center = new(rect.X + (rect.Width * 0.5f), rect.Y + (rect.Height * 0.5f));
            if (art is not null && catalog.TryGet(effects[i].EffectId, out StatusEffectDefinition def) &&
                art.TryGetUiIcon(def.Icon, out CompiledItemVectorArt? icon))
            {
                VectorRigRenderer.DrawItemIcon(batch, icon, center, rect.Width - 10f);
            }

            if (effects[i].IsTimed)
            {
                DrawRing(batch, center, (rect.Width * 0.5f) - 1.5f, effects[i].RemainingFraction);

                // A dark plate under the countdown keeps it legible over the icon art.
                batch.FillRectangle(new RectangleF(rect.X + 2f, rect.Bottom - CountdownPlateHeight - 2f, rect.Width - 4f, CountdownPlateHeight), UiPalette.BarShade);
            }

            if (i == _hovered || effects[i].EffectId == this.SelectedEffectId)
            {
                batch.DrawRectangle(rect, s_ring, 1f);
            }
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
        Span<char> stack = stackalloc char[4];
        for (int i = 0; i < count; i++)
        {
            RectangleF rect = StatusEffectStripLayout.Icon(i, viewportWidth, this.ShowMinimap, this.ColumnInset);
            LocalStatusEffect effect = effects[i];
            if (effect.Stacks > 1)
            {
                _ = effect.Stacks.TryFormat(stack, out int written, provider: System.Globalization.CultureInfo.InvariantCulture);
                ReadOnlySpan<char> stackSpan = stack[..written];
                float stackW = captionFont.MeasureString(stackSpan, TextLayoutOptions.Default, 1f).Width;
                spriteBatch.DrawOutlinedString(captionFont, stackSpan, new Vector2(rect.X + rect.Width - stackW - 2f, rect.Y + 1f), UiPalette.TextPrimary, outline, 1, 1f);
            }

            if (this.IconNumeral(in effect) is { } numeral)
            {
                // Top left: the stack count keeps the top right and the countdown the bottom left.
                spriteBatch.DrawOutlinedString(captionFont, numeral, new Vector2(rect.X + 2f, rect.Y + 1f), s_ring, outline, 1, 1f);
            }

            if (effect.IsTimed)
            {
                string countdown = DurationTextFormatter.FormatShort(_countdowns[i], effect.RemainingSeconds);
                // The next row (or the toasts) sits right under each icon, so the countdown goes inside it, bottom left.
                float countdownW = captionFont.MeasureString(countdown, TextLayoutOptions.Default, 1f).Width;
                float countdownY = rect.Bottom - CountdownPlateHeight - 2f + MathF.Floor((CountdownPlateHeight - captionFont.LineHeight) * 0.5f);
                spriteBatch.DrawOutlinedString(captionFont, countdown, new Vector2(MathF.Floor(rect.X + ((rect.Width - countdownW) * 0.5f)), countdownY), UiPalette.TextPrimary, outline, 1, 1f);
            }
        }

        if (!this.IsPanelOpen && _tooltipText is not null)
        {
            spriteBatch.DrawOutlinedString(numericFont, _tooltipText, new Vector2(_tooltipBox.X + TooltipTextInset, _tooltipBox.Y + 5f), UiPalette.TextPrimary, outline, 1, 1f);
        }

        if (this.IsPanelOpen && catalog.TryGet(this.SelectedEffectId, out StatusEffectDefinition def))
        {
            this.DrawPanelText(spriteBatch, uiFont, numericFont, def);
        }
    }

    /// <summary>Gets the level numeral drawn on an icon (bottom right), or <see langword="null"/> for level I.</summary>
    internal string? IconNumeral(in LocalStatusEffect effect) => _levels.IconNumeral(effect.Level);

    private static string ResolveSource(IWorldCombatView world, in LocalStatusEffect effect) =>
        (StatusSource)effect.SourceKind switch
        {
            StatusSource.Monster or StatusSource.HeavyHit when world.ResolveMonsterNameKey(effect.SourceId) is { } key => GameText.Get(key),
            StatusSource.Monster => GameText.Get("status_effects.source.monster"),
            StatusSource.HeavyHit => GameText.Get("status_effects.source.heavy_hit"),
            StatusSource.Food => GameText.Get("status_effects.source.food"),
            StatusSource.Needs => GameText.Get("status_effects.source.needs"),
            StatusSource.Sleep => GameText.Get("status_effects.source.sleep"),
            StatusSource.Skill => GameText.Get("status_effects.source.skill"),
            StatusSource.None => GameText.Get("status_effects.source.none"),
            _ => GameText.Get("status_effects.source.none"),
        };

    private static void DrawRing(GeometryBatch batch, Vector2 center, float radius, float fraction)
    {
        int segments = s_ringPoints.Length - 1;
        int lit = (int)MathF.Ceiling(segments * Math.Clamp(fraction, 0f, 1f));
        for (int s = 0; s < lit; s++)
        {
            // Clockwise from 12 o'clock; the lit arc shrinks as the effect runs out.
            batch.DrawLine(
                center + (s_ringPoints[s] * radius),
                center + (s_ringPoints[s + 1] * radius),
                s_ring,
                2f);
        }
    }

    private static Vector2[] BuildRingPoints(int segments)
    {
        Vector2[] pts = new Vector2[segments + 1];
        for (int s = 0; s <= segments; s++)
        {
            float a = (-MathF.PI * 0.5f) + (s * MathF.Tau / segments);
            pts[s] = new Vector2(MathF.Cos(a), MathF.Sin(a));
        }

        return pts;
    }

    private static CachedText[] CreateTexts(int count)
    {
        CachedText[] texts = new CachedText[count];
        for (int i = 0; i < count; i++)
        {
            texts[i] = new CachedText();
        }

        return texts;
    }

    private string? FormatMagnitude(StatusEffectDefinition def, in LocalStatusEffect effect)
    {
        if (def.Stun)
        {
            return GameText.Get("status_effects.magnitude.stun");
        }

        if (def.Root)
        {
            return GameText.Get("status_effects.magnitude.root");
        }

        if (def.Magnitude > 0f && def.TickIntervalSeconds > 0f)
        {
            if (def.IsPercentMaxHealth)
            {
                float pct = effect.Magnitude * 100f;
                int decimals = MathF.Abs(pct - MathF.Round(pct)) < 0.005f ? 0
                    : MathF.Abs((pct * 10f) - MathF.Round(pct * 10f)) < 0.005f ? 1 : 2;
                return _magnitude.Format(
                    "status_effects.magnitude.damage_percent",
                    new TextArg("percent", pct, decimals),
                    new TextArg("interval", DurationTextFormatter.Format(_interval, def.TickIntervalSeconds)));
            }

            return _magnitude.Format(
                "status_effects.magnitude.damage",
                new TextArg("amount", effect.Magnitude, MathF.Round(effect.Magnitude) == effect.Magnitude ? 0 : 2),
                new TextArg("interval", DurationTextFormatter.Format(_interval, def.TickIntervalSeconds)));
        }

        if (def.DamageDealtMultiplier != 1f)
        {
            return _magnitude.Format("status_effects.magnitude.damage_dealt", new TextArg("value", effect.Magnitude, 2));
        }

        if (def.ViewRadiusMultiplier != 1f)
        {
            return _magnitude.Format("status_effects.magnitude.view", new TextArg("value", effect.Magnitude, 2));
        }

        if (def.HealthRegenMultiplier != 1f)
        {
            return _magnitude.Format("status_effects.magnitude.health_regen", new TextArg("value", effect.Magnitude, 2));
        }

        if (def.StaminaRegenMultiplier != 1f)
        {
            return _magnitude.Format("status_effects.magnitude.stamina_regen", new TextArg("value", effect.Magnitude, 2));
        }

        return effect.Magnitude is > 0f and < 1f
            ? _magnitude.Format("status_effects.magnitude.speed", new TextArg("value", effect.Magnitude, 2))
            : null;
    }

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
        _tooltipAccent = def.Category == StatusCategory.Buff ? s_buffFrame : s_debuffFrame;
        float width = font.MeasureString(_tooltipText, TextLayoutOptions.Default, 1f).Width + TooltipTextInset + UiMetrics.Space2;
        _tooltipBox = StatusEffectStripLayout.Tooltip(width, _hovered, viewportWidth, this.ShowMinimap, this.ColumnInset);
    }

    private void DrawPanelText(SpriteBatch spriteBatch, BitmapFont uiFont, BitmapFont numericFont, StatusEffectDefinition def)
    {
        ColorRgba outline = UiPalette.TextOutline;
        float x = _panel.X + PanelPadding;
        float y = _panel.Y + PanelPadding;
        ColorRgba titleColor = def.Category == StatusCategory.Buff ? s_buffFrame : s_debuffFrame;
        spriteBatch.DrawOutlinedString(numericFont, _panelTitle, new Vector2(x, y), titleColor, outline, 1, 1.15f);
        y += 24f;
        float textWidth = _panel.Width - (PanelPadding * 2f);
        spriteBatch.DrawOutlinedString(uiFont, _descriptions.Text(def.Key, def.Key), new Vector2(x, y), new TextLayoutOptions(textWidth, wordWrap: true), UiPalette.TextPrimary, outline, 1, 1f);
        y += _descriptionHeight + 8f;
        for (int i = 0; i < _panelLines.Count; i++)
        {
            spriteBatch.DrawOutlinedString(numericFont, _panelLines[i], new Vector2(x, y), UiPalette.TextPrimary, outline, 1, 1f);
            y += LineHeight;
        }
    }
}

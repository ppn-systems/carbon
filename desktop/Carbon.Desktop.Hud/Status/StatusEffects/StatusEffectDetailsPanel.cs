// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Combat.Statuses;
using Carbon.Combat.Statuses.Config;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Localization.Text;
using Carbon.Desktop.Abstractions.StatusEffects;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Hud.Status.StatusEffects;

/// <summary>
/// The details panel of one status effect: name with level, description, remaining time, level, stacks, source and
/// magnitude.
/// </summary>
internal sealed class StatusEffectDetailsPanel(DerivedTextCache names, StatusLevelLabels levels)
{
    private const float PanelPadding = 12f;
    private const float LineHeight = 18f;

    private readonly DerivedTextCache _descriptions = new("status_effects.", ".desc");
    private readonly CachedText _remaining = new();
    private readonly CachedText _remainingTime = new();
    private readonly CachedText _stacks = new();
    private readonly CachedText _source = new();
    private readonly CachedText _magnitude = new();
    private readonly CachedText _interval = new();
    private readonly List<string> _lines = new(7);
    private float _descriptionHeight;
    private ColorRgba _accent;

    /// <summary>Gets the panel's rectangle as last prepared.</summary>
    public RectangleF Bounds { get; private set; }

    /// <summary>Gets the title prepared this frame (the name with its level, ADR-036 D6).</summary>
    public string Title { get; private set; } = string.Empty;

    /// <summary>Gets the lines prepared this frame.</summary>
    public IReadOnlyList<string> Lines => _lines;

    /// <summary>Drops the lines of the last frame.</summary>
    public void Clear() => _lines.Clear();

    /// <summary>Formats the panel of <paramref name="effect"/> and places it beside the strip.</summary>
    public void Prepare(IWorldCombatView combat, BitmapFont font, StatusEffectDefinition def, in LocalStatusEffect effect, int viewportWidth, bool showMinimap, float columnInset)
    {
        _lines.Add(effect.IsTimed
            ? _remaining.Format("status_effects.remaining", new TextArg("time", DurationTextFormatter.Format(_remainingTime, effect.RemainingSeconds)))
            : GameText.Get("status_effects.while_active"));
        if (def.MaxLevel > 1 || effect.Level > 1)
        {
            _lines.Add(levels.PanelLine(effect.Level));
        }

        if (def.MaxStacks > 1)
        {
            _lines.Add(_stacks.Format("status_effects.stacks", new TextArg("count", effect.Stacks)));
        }

        _lines.Add(_source.Format("status_effects.source", new TextArg("source", ResolveSource(combat, effect))));
        if (this.FormatMagnitude(def, effect) is { } magnitude)
        {
            _lines.Add(magnitude);
        }

        _accent = def.Category == StatusCategory.Buff ? StatusEffectIconPainter.BuffColor : StatusEffectIconPainter.DebuffColor;
        this.Title = levels.NameWithLevel(names.Text(def.Key, def.Key), effect.Level);
        string description = _descriptions.Text(def.Key, def.Key);
        float textWidth = StatusEffectStripLayout.PanelWidth - (PanelPadding * 2f);
        _descriptionHeight = font.MeasureString(description, new TextLayoutOptions(textWidth, wordWrap: true), 1f).Height;
        float height = (PanelPadding * 2f) + 24f + _descriptionHeight + 8f + ((_lines.Count + 1) * LineHeight) + 6f;
        this.Bounds = StatusEffectStripLayout.Panel(height, viewportWidth, showMinimap, columnInset);
    }

    public void DrawSkin(SpriteBatch spriteBatch, NineSliceUiSkin skin)
    {
        RectangleF bounds = this.Bounds;
        HudPlate.Draw(spriteBatch, skin, in bounds, edge: _accent);
    }

    public void DrawText(SpriteBatch spriteBatch, BitmapFont uiFont, BitmapFont numericFont, StatusEffectDefinition def)
    {
        ColorRgba outline = UiPalette.TextOutline;
        float x = this.Bounds.X + PanelPadding;
        float y = this.Bounds.Y + PanelPadding;
        ColorRgba titleColor = def.Category == StatusCategory.Buff ? StatusEffectIconPainter.BuffColor : StatusEffectIconPainter.DebuffColor;
        spriteBatch.DrawOutlinedString(numericFont, this.Title, new Vector2(x, y), titleColor, outline, 1.15f);
        y += 24f;
        float textWidth = this.Bounds.Width - (PanelPadding * 2f);
        spriteBatch.DrawOutlinedString(uiFont, _descriptions.Text(def.Key, def.Key), new Vector2(x, y), new TextLayoutOptions(textWidth, wordWrap: true), UiPalette.TextPrimary, outline, 1f);
        y += _descriptionHeight + 8f;
        for (int i = 0; i < _lines.Count; i++)
        {
            spriteBatch.DrawOutlinedString(numericFont, _lines[i], new Vector2(x, y), UiPalette.TextPrimary, outline, 1f);
            y += LineHeight;
        }
    }

    private static string ResolveSource(IWorldCombatView combat, in LocalStatusEffect effect) =>
        (StatusSource)effect.SourceKind switch
        {
            StatusSource.Monster or StatusSource.HeavyHit when combat.ResolveMonsterNameKey(effect.SourceId) is { } key => GameText.Get(key),
            StatusSource.Monster => GameText.Get("status_effects.source.monster"),
            StatusSource.HeavyHit => GameText.Get("status_effects.source.heavy_hit"),
            StatusSource.Food => GameText.Get("status_effects.source.food"),
            StatusSource.Needs => GameText.Get("status_effects.source.needs"),
            StatusSource.Sleep => GameText.Get("status_effects.source.sleep"),
            StatusSource.Spring => GameText.Get("status_effects.source.spring"),
            StatusSource.Skill => GameText.Get("status_effects.source.skill"),
            StatusSource.None => GameText.Get("status_effects.source.none"),
            _ => GameText.Get("status_effects.source.none"),
        };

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

        StatusModifiers modifiers = def.ModifiersAt(effect.Level);
        return StatusHeadlineRule.Of(def.MagnitudeAt(effect.Level), in modifiers) switch
        {
            StatusHeadline.Magnitude => this.FormatDamage(def, effect.Magnitude),
            StatusHeadline.MoveSpeed => this.FormatMultiplier("status_effects.magnitude.speed", effect.Magnitude),
            StatusHeadline.DamageDealt => this.FormatMultiplier("status_effects.magnitude.damage_dealt", effect.Magnitude),
            StatusHeadline.ViewRadius => this.FormatMultiplier("status_effects.magnitude.view", effect.Magnitude),
            StatusHeadline.HealthRegen => this.FormatMultiplier("status_effects.magnitude.health_regen", effect.Magnitude),
            StatusHeadline.StaminaRegen => this.FormatMultiplier("status_effects.magnitude.stamina_regen", effect.Magnitude),
            // A derived effect without a modifier sends the pace its need leaves.
            StatusHeadline.None or _ => effect.Magnitude is > 0f and < 1f
                ? this.FormatMultiplier("status_effects.magnitude.speed", effect.Magnitude)
                : null,
        };
    }

    private string FormatMultiplier(string key, float value) => _magnitude.Format(key, new TextArg("value", value, 2));

    private string FormatDamage(StatusEffectDefinition def, float magnitude)
    {
        if (def.IsPercentMaxHealth)
        {
            float pct = magnitude * 100f;
            int decimals = MathF.Abs(pct - MathF.Round(pct)) < 0.005f ? 0
                : MathF.Abs((pct * 10f) - MathF.Round(pct * 10f)) < 0.005f ? 1 : 2;
            return _magnitude.Format(
                "status_effects.magnitude.damage_percent",
                new TextArg("percent", pct, decimals),
                new TextArg("interval", DurationTextFormatter.Format(_interval, def.TickIntervalSeconds)));
        }

        return _magnitude.Format(
            "status_effects.magnitude.damage",
            new TextArg("amount", magnitude, MathF.Round(magnitude) == magnitude ? 0 : 2),
            new TextArg("interval", DurationTextFormatter.Format(_interval, def.TickIntervalSeconds)));
    }
}

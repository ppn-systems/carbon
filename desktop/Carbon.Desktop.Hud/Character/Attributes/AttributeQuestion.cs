// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Entities.Growth;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Hud.Common;
using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Desktop.Ui.Controls;
using Carbon.Desktop.Ui.Controls.Layout;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.Ui.Skin.Elements;
using Carbon.Progression.Config;

namespace Carbon.Desktop.Hud.Character.Attributes;

/// <summary>
/// "How many steps of this attribute?": a stepper with Max, the price of the chosen amount and what it gives. The server
/// decides whether the Potential is spent.
/// </summary>
internal sealed class AttributeQuestion
{
    private readonly IWorldCombatView _combat;

    internal AttributeQuestion(IWorldCombatView combat) => _combat = combat;

    private const int MaxPerQuestion = 1000;

    private readonly SpendDialog _dialog = new(hasStepper: true);
    private readonly CachedLabel<(PrimaryAttributeId Attribute, ProgressionConfig Config, int Steps, int Version)> _gain = new();
    private readonly CachedLabel<(ulong Cost, bool Short, ulong Have, int Version)> _price = new();
    private readonly CachedLabel<(int Steps, int Language)> _amount = new();
    private PrimaryAttributeId _attribute;
    private int _steps = 1;

    /// <summary>Gets the attribute asked about, or null while closed.</summary>
    public PrimaryAttributeId? Attribute => _dialog.IsOpen ? _attribute : null;

    public int Steps => _steps;

    public void Open(PrimaryAttributeId attribute, double now)
    {
        _attribute = attribute;
        _steps = 1;
        _dialog.Open(now);
    }

    public void Close() => _dialog.Close();

    /// <returns>The steps of <see cref="Attribute"/> the player confirmed, or 0.</returns>
    public ushort Click(IWorldCombatView combat, Vector2 mouse, int viewportWidth, int viewportHeight, bool shift, double now)
    {
        if (!_dialog.IsOpen || !this.TryBounds(combat, out ProgressionConfig? cfg, out int limit))
        {
            _dialog.Close();
            return 0;
        }

        AttributeCostConfig curve = cfg.AttributeSteps.GetAttributeCost(_attribute);
        uint taken = combat.Growth.GetAttributePoints(_attribute);
        int by = shift ? UiStepper.ShiftStep : 1;
        switch (_dialog.Click(mouse, viewportWidth, viewportHeight, now))
        {
            case UiDialogPart.Minus:
                _steps = Math.Max(1, _steps - by);
                break;
            case UiDialogPart.Plus:
                _steps = Math.Min(limit, _steps + by);
                break;
            case UiDialogPart.Max:
                _steps = Math.Max(1, Affordable(curve, taken, limit, combat.LocalPlayerPotential));
                break;
            case UiDialogPart.Confirm when combat.LocalPlayerPotential >= curve.ComputeBatchCost(taken, (uint)_steps):
                _dialog.Close();
                return (ushort)_steps;
            case UiDialogPart.Outside:
            case UiDialogPart.Body:
            case UiDialogPart.Cancel:
            case UiDialogPart.Confirm:
            default:
                break;
        }

        return 0;
    }

    public void CollectFocus(HudFocusTargets targets, int viewportWidth, int viewportHeight) =>
        _dialog.CollectFocus(targets, viewportWidth, viewportHeight);

    public void Draw(in HudWindowFrame f, bool pointerDown)
    {
        if (!_dialog.IsVisible)
        {
            return;
        }

        UiDialogContent content = default;
        SpendAmount amount = default;
        if (_dialog.IsOpen)
        {
            if (this.TryBounds(_combat, out ProgressionConfig? cfg, out int limit))
            {
                (content, amount) = this.Ask(_combat, cfg, limit);
            }
            else
            {
                _dialog.Close();
            }
        }

        _dialog.Draw(in f, in content, in amount, pointerDown);
    }

    /// <summary>Gets the most steps, up to <paramref name="limit"/>, that <paramref name="potential"/> pays for.</summary>
    internal static int Affordable(AttributeCostConfig curve, uint taken, int limit, ulong potential)
    {
        int low = 0;
        int high = limit;
        while (low < high)
        {
            int middle = (low + high + 1) / 2;
            if (curve.ComputeBatchCost(taken, (uint)middle) <= potential)
            {
                low = middle;
            }
            else
            {
                high = middle - 1;
            }
        }

        return low;
    }

    /// <summary>Gets what a step count of <paramref name="attribute"/> gives.</summary>
    internal static string FormatGain(PrimaryAttributeId attribute, ProgressionConfig cfg, int steps)
    {
        StatBlock? block = cfg.Attributes.Get(attribute);
        return block is null ? "+" + GameText.Numbers.Quantity(steps) : StatText.Gain(block, (uint)steps);
    }

    internal (UiDialogContent Content, SpendAmount Amount) Ask(IWorldCombatView combat, ProgressionConfig cfg, int limit)
    {
        _steps = Math.Clamp(_steps, 1, limit);
        ulong cost = cfg.AttributeSteps.GetAttributeCost(_attribute).ComputeBatchCost(combat.Growth.GetAttributePoints(_attribute), (uint)_steps);
        bool affordable = combat.LocalPlayerPotential >= cost;
        // A price that cannot be paid says so in words: a dialog has no cross, and muting alone is colour.
        string price = _price.Get(
            (cost, !affordable, affordable ? 0UL : combat.LocalPlayerPotential, GameText.Current.Version),
            static k => k.Short
                ? GameText.Format("character.tn_short", new TextArg("tn", k.Cost), new TextArg("have", k.Have))
                : GameText.Format("character.tn_cost", new TextArg("tn", k.Cost)));
        string gain = _gain.Get(
            (_attribute, cfg, _steps, GameText.Current.Version),
            static k => FormatGain(k.Attribute, k.Config, k.Steps));
        UiDialogContent content = new(
            StatText.NameOf(_attribute),
            price,
            affordable ? UiPalette.TextWarm : UiPalette.TextMuted,
            gain,
            GameText.Get("character.upgrade_confirm"),
            GameText.Get("character.respec_cancel"),
            UiButtonKind.Primary,
            HasStepper: true,
            HasMax: true,
            ConfirmDisabled: !affordable);
        SpendAmount amount = new(_steps, 1, limit, _amount.Get((_steps, GameText.Current.Version), static k => "+" + GameText.Numbers.Quantity(k.Steps)), GameText.Get("craft.max"));
        return (content, amount);
    }

    private bool TryBounds(IWorldCombatView combat, [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out ProgressionConfig? cfg, out int limit)
    {
        cfg = combat.Progression?.Current;
        limit = cfg is null
            ? 0
            : (int)Math.Min(MaxPerQuestion, cfg.AttributeSteps.GetRemainingSteps(_attribute, combat.Growth.GetAttributePoints(_attribute), combat.LocalPlayerPower));
        return limit > 0;
    }
}

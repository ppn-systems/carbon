// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Hud.Common;
using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Desktop.Ui.Controls.Layout;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.Ui.Skin.Elements;

namespace Carbon.Desktop.Hud.Character.Attributes;

/// <summary>
/// "Reset the attributes?" (ADR-081): the Potential that comes back, the elixir it costs and, without one, where to get
/// it. Closes by itself when nothing is left to reset.
/// </summary>
internal sealed class RespecQuestion
{
    private readonly IWorldCombatView _combat;
    private readonly IWorldInventoryView _inventory;

    internal RespecQuestion(IWorldCombatView combat, IWorldInventoryView inventory)
    {
        _combat = combat;
        _inventory = inventory;
    }

    private readonly SpendDialog _dialog = new();
    private readonly CachedLabel<(ulong RefundTn, int Version)> _refund = new();
    private readonly CachedLabel<(bool Creative, int Count, int Version)> _body = new();

    public bool IsOpen => _dialog.IsOpen;

    public void Open(double now) => _dialog.Open(now);

    public void Close() => _dialog.Close();

    /// <returns>Whether the player confirmed the reset.</returns>
    public bool Click(IWorldCombatView combat, IWorldInventoryView inventory, Vector2 mouse, int viewportWidth, int viewportHeight, double now)
    {
        if (!AttributeRespec.HasAllocatedSteps(combat))
        {
            _dialog.Close();
            return false;
        }

        if (_dialog.Click(mouse, viewportWidth, viewportHeight, now) != UiDialogPart.Confirm || !CanPay(combat, inventory))
        {
            return false;
        }

        _dialog.Close();
        return true;
    }

    public void CollectFocus(HudFocusTargets targets, int viewportWidth, int viewportHeight) =>
        _dialog.CollectFocus(targets, viewportWidth, viewportHeight);

    public void Draw(in HudWindowFrame f, bool pointerDown)
    {
        if (_dialog.IsOpen && !AttributeRespec.HasAllocatedSteps(_combat))
        {
            _dialog.Close();
        }

        if (!_dialog.IsVisible)
        {
            return;
        }

        UiDialogContent content = _dialog.IsOpen ? this.Ask(_combat, _inventory) : default;
        _dialog.Draw(in f, in content, default, pointerDown);
    }

    /// <summary>Gets what is asked about the hero and the bag.</summary>
    internal UiDialogContent Ask(IWorldCombatView combat, IWorldInventoryView inventory)
    {
        bool creative = combat.IsLocalPlayerCreative;
        int elixirs = AttributeRespec.CountBackpackElixirs(inventory);
        string refund = _refund.Get(
            (AttributeRespec.ComputeRefundPotential(combat, combat.Progression?.Current), GameText.Current.Version),
            static k => GameText.Format("character.respec_refund", new TextArg("tn", k.RefundTn)));
        string body = _body.Get(
            (creative, elixirs, GameText.Current.Version),
            static k => k.Creative
                ? GameText.Get("character.respec_cost_creative") + "\n" + GameText.Get("character.respec_note")
                : GameText.Format("character.respec_cost_item", new TextArg("count", k.Count)) + "\n" +
                    GameText.Get(k.Count > 0 ? "character.respec_note" : "character.respec_sources"));

        return new UiDialogContent(
            GameText.Get("character.respec_title"),
            refund,
            UiPalette.SuccessText,
            body,
            GameText.Get("character.respec_confirm"),
            GameText.Get("character.respec_cancel"),
            UiButtonKind.Primary,
            ConfirmDisabled: !CanPay(combat, inventory));
    }

    private static bool CanPay(IWorldCombatView combat, IWorldInventoryView inventory) =>
        combat.IsLocalPlayerCreative || AttributeRespec.CountBackpackElixirs(inventory) > 0;
}

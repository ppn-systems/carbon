// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.Abstractions.Hud;
using Carbon.Desktop.Hud.Common;
using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Desktop.Ui.Controls;
using Carbon.Desktop.Ui.Controls.Layout;
using Carbon.Graphics.Batching;

namespace Carbon.Desktop.Hud.Character.Attributes;

/// <summary>
/// A window's question before it spends: the shared <see cref="UiConfirmDialog"/> with what every such question needs. A
/// click outside is Cancel, the second half of a double click on the opener cannot confirm, and the focus reaches Cancel
/// before anything that spends.
/// </summary>
internal sealed class SpendDialog(bool hasStepper = false)
{
    private readonly UiConfirmDialog _panel = new();
    private readonly AskFirst<bool> _asked = new();

    public bool IsOpen { get; private set; }

    /// <summary>Gets whether anything of the dialog is on screen, also while it leaves.</summary>
    public bool IsVisible => this.IsOpen || _panel.IsVisible;

    /// <summary>Opens the question at <paramref name="now"/> seconds.</summary>
    public void Open(double now)
    {
        this.IsOpen = true;
        _asked.Ask(true, now);
    }

    public void Close() => this.IsOpen = false;

    /// <summary>Gets where the dialog stands once it has risen.</summary>
    public UiDialogLayout Layout(int viewportWidth, int viewportHeight) =>
        UiDialogLayout.For(viewportWidth, viewportHeight, hasCell: false, hasStepper, hasMax: hasStepper);

    /// <summary>
    /// Takes a click: <see cref="UiDialogPart.Cancel"/> closes, and a confirm too soon after the opening comes back as
    /// <see cref="UiDialogPart.Body"/>. The caller closes on the confirm it accepts.
    /// </summary>
    public UiDialogPart Click(Vector2 mouse, int viewportWidth, int viewportHeight, double now)
    {
        UiDialogPart part = this.Layout(viewportWidth, viewportHeight).HitTest(mouse);
        if (part is UiDialogPart.Cancel or UiDialogPart.Outside)
        {
            this.Close();
            return UiDialogPart.Cancel;
        }

        return part == UiDialogPart.Confirm && _asked.IsDoubleClick(now) ? UiDialogPart.Body : part;
    }

    public void CollectFocus(HudFocusTargets targets, int viewportWidth, int viewportHeight)
    {
        UiDialogLayout layout = this.Layout(viewportWidth, viewportHeight);
        targets.Add(layout.Cancel);
        if (hasStepper)
        {
            targets.Add(layout.Minus);
            targets.Add(layout.Plus);
            targets.Add(layout.Max);
        }

        targets.Add(layout.Confirm);
    }

    /// <summary>Draws the dialog over its window; <paramref name="content"/> is read only while it is open.</summary>
    public void Draw(in HudWindowFrame f, in UiDialogContent content, in SpendAmount amount, bool pointerDown)
    {
        _panel.Update(this.IsOpen, in content, f.AnimTime, f.ReduceMotion);
        if (!_panel.IsVisible)
        {
            return;
        }

        float alpha = _panel.Alpha;
        UiDialogLayout layout = _panel.Layout(f.ViewportWidth, f.ViewportHeight);

        f.SpriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: f.ScreenProj);
        _panel.Draw(f.SpriteBatch, f.Skin, f.ViewportWidth, f.ViewportHeight, f.Mouse, pointerDown);
        if (hasStepper)
        {
            UiStepper.Draw(f.SpriteBatch, f.Skin, layout.Stepper, amount.Value, amount.Minimum, amount.Maximum, hasMax: true, f.Mouse, pointerDown, alpha);
        }

        f.SpriteBatch.End();

        f.SpriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: f.ScreenProj);
        _panel.DrawText(f.SpriteBatch, f.Fonts.Ui, f.ViewportWidth, f.ViewportHeight, f.Mouse, pointerDown);
        if (hasStepper)
        {
            UiStepper.DrawText(f.SpriteBatch, f.Fonts.Ui, layout.Stepper, amount.Text, amount.MaxLabel, alpha);
        }

        f.SpriteBatch.End();
    }
}

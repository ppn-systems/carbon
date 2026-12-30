// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Ui.Controls.Layout;

/// <summary>The rectangles of a confirm dialog: 400 units wide in the middle of the screen, read by drawing, clicks and focus.</summary>
internal readonly record struct UiDialogLayout(RectangleF Box, bool HasCell, bool HasStepper, bool HasMax = false)
{
    public const float Width = 400f;
    public const float CellSide = 44f;

    private const float Pad = 16f;
    private const float TitleHeight = 22f;
    private const float BodyHeight = 60f;
    private const float StepperHeight = 28f;
    private const float ButtonHeight = 32f;
    private const float Gap = 8f;
    private const float Section = 12f;

    public static UiDialogLayout For(int viewportWidth, int viewportHeight, bool hasCell, bool hasStepper, bool hasMax = false)
    {
        float height = Pad + TitleHeight + Section + BodyHeight + (hasStepper ? Gap + StepperHeight : 0f) + Section + ButtonHeight + Pad;
        RectangleF box = new(MathF.Floor((viewportWidth - Width) * 0.5f), MathF.Floor((viewportHeight - height) * 0.5f), Width, height);
        return new UiDialogLayout(box, hasCell, hasStepper, hasMax);
    }

    public Vector2 TitleAt => new(this.Box.X + Pad, this.Box.Y + Pad - 2f);

    public RectangleF Cell => new(this.Box.X + Pad, this.Box.Y + Pad + TitleHeight + Section, CellSide, CellSide);

    public RectangleF Body
    {
        get
        {
            float left = this.HasCell ? this.Cell.Right + Section : this.Box.X + Pad;
            return new RectangleF(left, this.Box.Y + Pad + TitleHeight + Section, this.Box.Right - Pad - left, BodyHeight);
        }
    }

    public RectangleF Stepper => new(this.Box.X + Pad, this.Body.Bottom + Gap, Width - (Pad * 2f), StepperHeight);

    public RectangleF Confirm => new(this.Box.X + Pad, this.Box.Bottom - Pad - ButtonHeight, (Width - (Pad * 2f) - Gap) * 0.5f, ButtonHeight);

    public RectangleF Cancel => new(this.Confirm.Right + Gap, this.Confirm.Y, this.Confirm.Width, ButtonHeight);

    public RectangleF Minus => UiStepper.MinusRect(this.Stepper);

    public RectangleF Plus => UiStepper.PlusRect(this.Stepper, this.HasMax);

    public RectangleF Max => UiStepper.MaxRect(this.Stepper);

    public UiDialogPart HitTest(Vector2 point) =>
        this.Confirm.Contains(point) ? UiDialogPart.Confirm
        : this.Cancel.Contains(point) ? UiDialogPart.Cancel
        : this.HasStepper && this.Minus.Contains(point) ? UiDialogPart.Minus
        : this.HasStepper && this.Plus.Contains(point) ? UiDialogPart.Plus
        : this.HasStepper && this.HasMax && this.Max.Contains(point) ? UiDialogPart.Max
        : this.Box.Contains(point) ? UiDialogPart.Body
        : UiDialogPart.Outside;

    /// <summary>Gets the same layout moved down by <paramref name="offset"/>, as it is drawn while it rises.</summary>
    public UiDialogLayout Lowered(float offset) => this with { Box = new RectangleF(this.Box.X, this.Box.Y + offset, this.Box.Width, this.Box.Height) };
}

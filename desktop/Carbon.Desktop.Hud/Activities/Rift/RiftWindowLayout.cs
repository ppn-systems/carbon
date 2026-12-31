// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Ui.Controls;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.Ui.Skin.Panels;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Hud.Activities.Rift;

/// <summary>Where the parts of the rift window are.</summary>
internal static class RiftWindowLayout
{
    public const float PanelW = 520f;
    public const float PanelH = 440f;

    /// <summary>Rows of the member list.</summary>
    public const int MemberRows = 5;

    private const float ButtonW = 180f;
    private const float ButtonH = 36f;
    private const float StepperW = 220f;
    private const float HalfW = (PanelW - (UiMetrics.WindowInset * 2f) - UiMetrics.WindowCardGap) * 0.5f;
    private const float StepperY = 92f;
    private const float CompanionH = 22f;

    public static RectangleF Panel(int viewportWidth, int viewportHeight) =>
        new(MathF.Round((viewportWidth - PanelW) * 0.5f), MathF.Round((viewportHeight - PanelH) * 0.5f), PanelW, PanelH);

    public static RectangleF Close(in RectangleF panel) => UiWindowFrame.CloseRect(in panel);

    public static RectangleF Stepper(in RectangleF panel) =>
        new(panel.X + ((PanelW - StepperW) * 0.5f), panel.Y + StepperY, StepperW, UiStepper.Height);

    public static RectangleF TierDown(in RectangleF panel) => UiStepper.MinusRect(Stepper(in panel));

    public static RectangleF TierUp(in RectangleF panel) => UiStepper.PlusRect(Stepper(in panel), hasMax: false);

    public static RectangleF TierText(in RectangleF panel) => UiStepper.ValueRect(Stepper(in panel), hasMax: false);

    public static RectangleF Primary(in RectangleF panel) => new(panel.X + ((PanelW - ButtonW) * 0.5f), Status(in panel).Y - UiMetrics.Space2 - ButtonH, ButtonW, ButtonH);

    public static RectangleF Agree(in RectangleF panel)
    {
        RectangleF primary = Primary(in panel);
        return new RectangleF(panel.X + (PanelW * 0.5f) - ButtonW - (UiMetrics.WindowCardGap * 0.5f), primary.Y, ButtonW, ButtonH);
    }

    public static RectangleF Decline(in RectangleF panel)
    {
        RectangleF agree = Agree(in panel);
        return new RectangleF(agree.Right + UiMetrics.WindowCardGap, agree.Y, ButtonW, ButtonH);
    }

    /// <summary>The card of who goes.</summary>
    public static RectangleF Company(in RectangleF panel) =>
        new(panel.X + UiMetrics.WindowInset, panel.Y + 130f, PanelW - (UiMetrics.WindowInset * 2f), 98f);

    /// <summary>One of a company of two or more: two columns, the rows in the middle of the card under its heading.</summary>
    public static RectangleF Companion(in RectangleF panel, int index, int count)
    {
        RectangleF card = Company(in panel);
        float width = MathF.Floor((card.Width - (UiMetrics.CardInset * 2f)) * 0.5f);
        float top = card.Y + 26f + MathF.Floor((card.Height - 30f - ((count + 1) / 2 * CompanionH)) * 0.5f);
        return new RectangleF(card.X + UiMetrics.CardInset + (index % 2 * width), top + (index / 2 * CompanionH), width, CompanionH);
    }

    /// <summary>The card of what is won at the chosen tier.</summary>
    public static RectangleF Prize(in RectangleF panel) =>
        new(panel.X + UiMetrics.WindowInset, panel.Y + 236f, HalfW, 100f);

    /// <summary>The card of what waits inside.</summary>
    public static RectangleF Ahead(in RectangleF panel) =>
        new(panel.X + UiMetrics.WindowInset + HalfW + UiMetrics.WindowCardGap, panel.Y + 236f, HalfW, 100f);

    /// <summary>One of the three signs of what waits.</summary>
    public static RectangleF Waiting(in RectangleF panel, int index)
    {
        RectangleF card = Ahead(in panel);
        float width = MathF.Floor((card.Width - UiMetrics.CardInset) / 3f);
        return new RectangleF(card.X + (UiMetrics.CardInset * 0.5f) + (index * width), card.Y + 28f, width, card.Height - 32f);
    }

    /// <summary>Why the button is off, above it.</summary>
    public static RectangleF Reason(in RectangleF panel) =>
        new(panel.X + UiMetrics.WindowInset, Primary(in panel).Y - 22f, PanelW - (UiMetrics.WindowInset * 2f), 18f);

    /// <summary>A rule of a rift for one, which has the room the list of members would take (ADR-189 D10).</summary>
    public static RectangleF AloneRule(in RectangleF panel, int index) =>
        new(panel.X + UiMetrics.WindowInset, panel.Y + 98f + (index * 124f), PanelW - (UiMetrics.WindowInset * 2f), 116f);

    public static RectangleF Rule(in RectangleF panel, int index) =>
        new(panel.X + UiMetrics.WindowInset, panel.Y + 72f + (index * 50f), PanelW - (UiMetrics.WindowInset * 2f), 46f);

    public static RectangleF Member(in RectangleF panel, int index) =>
        new(panel.X + UiMetrics.WindowInset, panel.Y + 180f + (index * 28f), PanelW - (UiMetrics.WindowInset * 2f), 24f);

    /// <summary>The line of the reward's cells and money after a cleared rift.</summary>
    public static RectangleF Reward(in RectangleF panel) =>
        new(panel.X + UiMetrics.WindowInset, panel.Y + 168f, PanelW - (UiMetrics.WindowInset * 2f), 44f);

    public static RectangleF Status(in RectangleF panel) =>
        new(panel.X + UiMetrics.WindowInset, panel.Bottom - UiMetrics.WindowInset - 18f, PanelW - (UiMetrics.WindowInset * 2f), 18f);

    public static bool Contains(Vector2 mouse, int viewportWidth, int viewportHeight) => Panel(viewportWidth, viewportHeight).Contains(mouse);
}

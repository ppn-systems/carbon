// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.World.Ports;
using System;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Localization.Text;
using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Desktop.Ui.Controls;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.Ui.Skin.Elements;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Hud.Activities.Bounties.Rendering;

/// <summary>The words under the stage: what is hunted, how far it is, the button and what is said beside it.</summary>
internal sealed class BountyPanePainter
{
    private readonly IWorldCombatView _combat;

    internal BountyPanePainter(IWorldCombatView combat) => _combat = combat;

    private readonly CachedText _count = new();
    private readonly CachedText _label = new();

    public static void DrawSkin(in HudWindowFrame f, in BountyPage page, in RectangleF panel, bool pointerDown)
    {
        if (page.Revealed && page.Contract is { RequiredCount: > 0 } c)
        {
            RectangleF gauge = BountyBoardLayout.Gauge(in panel);
            UiGauge.Draw(
                f.SpriteBatch, f.Skin, in gauge, Math.Clamp((float)c.CurrentCount / c.RequiredCount, 0f, 1f),
                c.CurrentCount >= c.RequiredCount ? UiPalette.SuccessText : BountyTierPalette.For(c.Tier).Accent);
        }

        if (page.Button is { } button)
        {
            RectangleF rect = BountyBoardLayout.Button(in panel);
            UiButton.Draw(f.SpriteBatch, f.Skin, in rect, button.Kind, UiButton.Resolve(in rect, f.Mouse, pointerDown, true));
        }
    }

    public void DrawText(in HudWindowFrame f, in BountyPage page, in RectangleF panel, bool pointerDown)
    {
        if (page.Contract is not { } c)
        {
            return;
        }

        ColorRgba accent = BountyTierPalette.For(c.Tier).Accent;
        string name = page.Revealed ? BountyTextFormatter.ResolveTargetName(_combat, c.TargetId) : GameText.Get("bounty.sealed_title");
        Centered(in f, name, BountyBoardLayout.Name(in panel), UiPalette.TextPrimary, UiMetrics.TitleScale);
        Centered(in f, BountyTextFormatter.GetTierName(c.Tier), BountyBoardLayout.Rank(in panel), accent, UiMetrics.CaptionScale);
        if (page.Revealed)
        {
            string count = _count.Format("bounty.count", new TextArg("cur", c.CurrentCount), new TextArg("req", c.RequiredCount));
            Centered(
                in f, count, BountyBoardLayout.Goal(in panel), c.CurrentCount >= c.RequiredCount ? UiPalette.SuccessText : UiPalette.TextWarm, UiMetrics.BodyScale);
        }
        else
        {
            Centered(in f, GameText.Get("bounty.sealed_line"), BountyBoardLayout.Goal(in panel), UiPalette.TextMuted, UiMetrics.BodyScale);
        }

        if (page.Button is { } button)
        {
            RectangleF rect = BountyBoardLayout.Button(in panel);
            UiButton.DrawLabel(f.SpriteBatch, f.Font, _label.Format(button.LabelKey), in rect, UiButton.Resolve(in rect, f.Mouse, pointerDown, true), UiMetrics.BodyScale);
        }

        // Where a button would be, why there is none; under the button of a taken contract, what giving it up costs.
        if (page.Pane is BountyPaneKind.Locked or BountyPaneKind.Exhausted)
        {
            bool locked = page.Pane == BountyPaneKind.Locked;
            Centered(
                in f, GameText.Get(locked ? "bounty.one_at_a_time" : "bounty.no_turns"), BountyBoardLayout.Button(in panel),
                locked ? UiPalette.TextWarm : UiPalette.DangerText, UiMetrics.BodyScale);
        }
        else if (page.Pane == BountyPaneKind.Active)
        {
            Centered(
                in f, GameText.Get("bounty.abandon_note"), BountyBoardLayout.Note(in panel),
                page.Board.PendingAbandonSlot == c.SlotIndex ? UiPalette.DangerText : UiPalette.TextMuted, UiMetrics.CaptionScale);
        }
    }

    private static void Centered(in HudWindowFrame f, string text, RectangleF line, ColorRgba color, float scale) =>
        UiText.DrawCenteredTruncatedText(f.SpriteBatch, f.Font, text, in line, line.Width, color, UiPalette.TextOutline, scale);
}

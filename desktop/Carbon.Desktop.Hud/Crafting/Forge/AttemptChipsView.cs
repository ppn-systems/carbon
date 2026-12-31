// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Localization.Text;
using Carbon.Desktop.Ui.Controls;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using static Carbon.Desktop.Hud.Crafting.Forge.ForgeAnvilLayout;

namespace Carbon.Desktop.Hud.Crafting.Forge;

/// <summary>
/// The chips of how many attempts a press asks for, beside the forge button, and under it the line that says how many the
/// bag and purse pay for, or in red why none (ADR-197 D4).
/// </summary>
internal sealed class AttemptChipsView
{
    // More than any press asks for: past it the number says nothing.
    private const int MostShown = 999;

    private readonly CachedText[] _labels = CachedText.CreateArray(AttemptChoice.Counts.Length);
    private readonly CachedText _paid = new();

    public void DrawSkin(in ForgeFrame frame, AttemptChoice choice)
    {
        ForgeContext forge = frame.Forge;
        for (int i = 0; i < AttemptChoice.Counts.Length; i++)
        {
            RectangleF chip = GetAttemptRect(forge.Ox, forge.Oy, i);
            UiChip.Draw(
                frame.Window.SpriteBatch, frame.Window.Skin, in chip, on: i == choice.Index, hover: frame.Window.Mouse is { } over && chip.Contains(over));
        }
    }

    /// <summary>Writes the chips and, unless the work plays, the line under them.</summary>
    /// <param name="frame">The window's picture.</param>
    /// <param name="choice">The picked chip.</param>
    /// <param name="refusal">The text key of why no attempt can run, or null.</param>
    /// <param name="payable">How many attempts the bag and purse pay for.</param>
    /// <param name="working">Whether an attempt plays.</param>
    public void DrawText(in ForgeFrame frame, AttemptChoice choice, string? refusal, int payable, bool working)
    {
        ForgeContext forge = frame.Forge;
        for (int i = 0; i < AttemptChoice.Counts.Length; i++)
        {
            RectangleF chip = GetAttemptRect(forge.Ox, forge.Oy, i);
            string label = _labels[i].Format("forge.scroll.choice", new TextArg("count", AttemptChoice.Counts[i]));
            UiChip.DrawText(frame.Window.SpriteBatch, frame.Window.Font, label, in chip, on: i == choice.Index);
        }

        if (working)
        {
            return;
        }

        RectangleF line = GetPaidRect(forge.Ox, forge.Oy);
        bool refused = refusal is not null;
        string text = refused ? GameText.Get(refusal!) : this.Paid(payable);
        UiText.DrawCenteredTruncatedText(
            frame.Window.SpriteBatch,
            frame.Window.Font,
            text,
            in line,
            line.Width,
            refused ? UiPalette.DangerText : UiPalette.TextMuted,
            UiPalette.TextOutline,
            UiMetrics.CaptionScale);
    }

    private string Paid(int payable) => payable > MostShown
        ? _paid.Format("forge.paid_many", new TextArg("count", MostShown))
        : _paid.Format(payable == 1 ? "forge.paid.one" : "forge.paid.other", new TextArg("count", payable));
}

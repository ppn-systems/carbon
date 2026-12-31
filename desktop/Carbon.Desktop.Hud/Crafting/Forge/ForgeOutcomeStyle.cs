// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Items.Forge;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Localization.Text;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Hud.Crafting.Forge;

/// <summary>How forge enhancement outcomes look: their colours in the odds bar and the caption of the one being played.</summary>
internal static class ForgeOutcomeStyle
{
    internal static ColorRgba Success => UiPalette.ConfirmBorder;

    internal static ColorRgba NoChange => UiPalette.TextMuted;

    internal static ColorRgba Downgrade => UiPalette.Ember;

    internal static ColorRgba Destroy => UiPalette.DangerBorder;

    internal static ColorRgba OutcomeTextColor(EnhancementOutcome outcome) => outcome switch
    {
        EnhancementOutcome.Success => UiPalette.SuccessText,
        EnhancementOutcome.Downgrade => UiPalette.Ember,
        EnhancementOutcome.Destroyed => UiPalette.DangerText,
        EnhancementOutcome.NoChange or EnhancementOutcome.None => UiPalette.TextMuted,
        _ => UiPalette.TextMuted,
    };

    internal static string DescribeOutcome(CachedText text, EnhancementOutcome outcome, byte newLevel) => outcome switch
    {
        EnhancementOutcome.Success => text.Format("forge.outcome.success", new TextArg("level", newLevel)),
        EnhancementOutcome.NoChange => GameText.Get("forge.outcome.no_change"),
        EnhancementOutcome.Downgrade => text.Format("forge.outcome.downgrade", new TextArg("level", newLevel)),
        EnhancementOutcome.Destroyed => GameText.Get("forge.outcome.destroyed"),
        EnhancementOutcome.None => string.Empty,
        _ => string.Empty,
    };
}

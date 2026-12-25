// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Common;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Hud.Crafting;

/// <summary>How forge enhancement outcomes look: their colours and the caption of the one being played.</summary>
internal static class ForgeOutcomeStyle
{
    internal static readonly ColorRgba Success = new(16, 185, 129, 240);
    internal static readonly ColorRgba NoChange = new(148, 163, 184, 240);
    internal static readonly ColorRgba Downgrade = new(249, 115, 22, 240);
    internal static readonly ColorRgba Destroy = new(225, 29, 72, 240);

    internal static ColorRgba OutcomeTextColor(EnhancementOutcome outcome) => outcome switch
    {
        EnhancementOutcome.Success => Success,
        EnhancementOutcome.Downgrade => Downgrade,
        EnhancementOutcome.Destroyed => Destroy,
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

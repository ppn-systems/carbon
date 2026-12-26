// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Frozen;
using System.Linq;

namespace Carbon.ScreenshotTool;

/// <summary>
/// The <c>CARBON_UI_PREVIEW</c> values the client can draw. Any other value would leave the plain world on screen, so
/// the scenario that names it fails.
/// </summary>
internal static class UiPreviews
{
    private static readonly FrozenSet<string> s_names = new[]
    {
        "achievement-banner", "achievements", "attribute-upgrade", "chat", "chat-answers", "chat-idle", "chat-menu",
        "chat-quiet", "chat-whisper", MomentCaptureDriver.Death, MomentCaptureDriver.Breakthrough, "guild-disband", "inventory", "jump", "level-up", "offers", "offline", "party-away", "party-confirm", "reconnecting",
        "signed-out", "social", "social-answer", "social-guild", "social-none", "toasts", "war-card", "war-offer",
        DuelPreview.ThreeCards, DuelPreview.WarFlags, DuelPreview.OutsideRing,
        SampleStatePreview.LootRow, SampleStatePreview.VitalsLow, SampleStatePreview.SkillsCooldown, SampleStatePreview.SkillCast, SampleStatePreview.BossOmen, SampleStatePreview.BossPhase, SampleStatePreview.SheetPotential,
        HudSayingPreview.LongToasts, HudSayingPreview.BountyDone, HudSayingPreview.PinnedColumn, HudSayingPreview.ChatLimit,
    }.ToFrozenSet(StringComparer.Ordinal);

    // Values with an argument after the colon (a slot, an icon index, a title id).
    private static readonly string[] s_prefixes = ["focus:", "inventory-destroy:", "inventory-split:", "inventory-tooltip:", "item-break:", "status-details:", "status-hover:", "title:"];

    /// <summary>Gets whether <paramref name="preview"/> names a state the client can draw.</summary>
    public static bool Knows(string preview)
    {
        ArgumentNullException.ThrowIfNull(preview);
        return s_names.Contains(preview) || s_prefixes.Any(p => preview.StartsWith(p, StringComparison.Ordinal));
    }
}

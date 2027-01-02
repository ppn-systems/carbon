// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.App.Abstractions.Connection;

namespace Carbon.ScreenshotTool.Previews;

/// <summary>
/// Every <c>CARBON_UI_PREVIEW</c> the client can draw; any other value would leave the plain world on screen, so the scenario
/// that names it fails. A new preview is its own file and one line here.
/// </summary>
internal static class PreviewList
{
    public static IReadOnlyList<PreviewEntry> All { get; } =
    [
        new("achievement-banner", static seed => new AchievementBannerPreview(seed)),
        new("achievements", static seed => new AchievementsPreview(seed)),
        new("auction:", static seed => new AuctionPreview(seed)),
        new("attribute-upgrade", static seed => new AttributeUpgradePreview(seed)),
        new("boss-omen", static seed => new BossOmenPreview(seed)),
        new("boss-phase", static seed => new BossPhasePreview(seed)),
        new("bounty:", static seed => new BountyPreview(seed)),
        new("bounty-claim", static seed => new BountyClaimPreview(seed)),
        new("bounty-done", static seed => new BountyDonePreview(seed)),
        new("breakthrough", static seed => new BreakthroughPreview(seed)),
        new("chat", static seed => new ChatPreview(seed, typing: true, aged: false)),
        new("chat-answers", static seed => new ChatAnswersPreview(seed, menu: false)),
        new("chat-idle", static seed => new ChatPreview(seed, typing: false, aged: true)),
        new("chat-limit", static seed => new ChatLimitPreview(seed)),
        new("chat-menu", static seed => new ChatAnswersPreview(seed, menu: true)),
        new("chat-quiet", static seed => new ChatPreview(seed, typing: false, aged: false)),
        new("chat-whisper", static seed => new ChatWhisperPreview(seed)),
        new("death", static seed => new DeathPreview(seed)),
        new("death-last", static seed => new LastDeathPreview(seed, looksOn: false)),
        new("duel-outside", static seed => new DuelOutsidePreview(seed)),
        new("focus:", static seed => new FocusPreview(seed)),
        new("guild-disband", static seed => new SocialPreview(seed)),
        new("heap-at-feet", static seed => new HeapAtFeetPreview(seed)),
        new("inventory", static seed => new InventoryPreview(seed)),
        new("inventory-destroy:", static seed => new InventoryDialogPreview(seed, split: false)),
        new("inventory-split:", static seed => new InventoryDialogPreview(seed, split: true)),
        new("inventory-tooltip:", static seed => new InventoryTooltipPreview(seed)),
        new("invite-cards", static seed => new InviteCardsPreview(seed)),
        new("item-break:", static seed => new ItemBreakPreview(seed)),
        new("jump", static _ => new ClientPreview()),
        new("lan-ask", static seed => new LanPreview(seed)),
        new("lan-menu", static seed => new LanPreview(seed)),
        new("lan-open", static seed => new LanPreview(seed)),
        new("level-up", static seed => new LevelUpPreview(seed)),
        new("looking-on", static seed => new LastDeathPreview(seed, looksOn: true)),
        new("loot-row", static seed => new LootRowPreview(seed)),
        new("mail:", static seed => new MailPreview(seed)),
        new("paused", static seed => new PausedPreview(seed)),
        new("pet:", static seed => new PetPreview(seed)),
        new("name-crowd", static seed => new NameCrowdPreview(seed, walk: false)),
        new("name-crowd-walk", static seed => new NameCrowdPreview(seed, walk: true)),
        new("offers", static seed => new OffersPreview(seed)),
        new("offline", static seed => new LinkPreview(seed, SessionLinkState.Offline)),
        new("party-away", static seed => new PartyPreview(seed, away: true)),
        new("party-confirm", static seed => new PartyConfirmPreview(seed)),
        new("pinned-column", static seed => new PinnedColumnPreview(seed)),
        new("quest-done:", static seed => new QuestPreview(seed, handsIn: true)),
        new("quest:", static seed => new QuestPreview(seed, handsIn: false)),
        new("quest-story:", static seed => new QuestStoryPreview(seed)),
        new("reconnecting", static seed => new LinkPreview(seed, SessionLinkState.Reconnecting)),
        new("sheet-potential", static seed => new SheetPotentialPreview(seed)),
        new("signed-out", static seed => new LinkPreview(seed, SessionLinkState.SignedOut)),
        new("skill-cast", static seed => new SkillCastPreview(seed)),
        new("sleep:", static seed => new SleepPreview(seed)),
        new("skills-cooldown", static seed => new SkillsCooldownPreview(seed)),
        new("skills-drill", static seed => new SkillsSamplePreview(seed)),
        new("skills-lacking", static seed => new SkillsSamplePreview(seed)),
        new("skills-rankup", static seed => new SkillsSamplePreview(seed)),
        new("skills-ranks", static seed => new SkillsSamplePreview(seed)),
        new("skills-ready", static seed => new SkillsSamplePreview(seed)),
        new("social", static seed => new SocialPreview(seed)),
        new("social-answer", static seed => new SocialAnswerPreview(seed)),
        new("social-guild", static seed => new SocialPreview(seed)),
        new("social-guild-alone", static seed => new SocialPreview(seed)),
        new("social-guild-member", static seed => new SocialPreview(seed)),
        new("social-none", static seed => new SocialPreview(seed)),
        new("status-details:", static seed => new StatusDetailsPreview(seed)),
        new("status-hover:", static seed => new StatusPreview(seed)),
        new("title:", static seed => new TitlePreview(seed)),
        new("toasts", static seed => new ToastsPreview(seed)),
        new("toasts-long", static seed => new LongToastsPreview(seed)),
        new("vitals-low", static seed => new VitalsLowPreview(seed)),
        new("war-card", static seed => new WarCardPreview(seed)),
        new("war-flags", static seed => new WarFlagsPreview(seed)),
        new("war-offer", static seed => new WarOfferPreview(seed)),
    ];

    /// <summary>Gets whether <paramref name="value"/> names a state the client can draw.</summary>
    public static bool Knows(string value) => Find(value) is not null;

    /// <summary>Makes the preview <paramref name="seed"/> names; the idle one when it names none.</summary>
    public static UiPreview Create(PreviewSeed seed)
    {
        ArgumentNullException.ThrowIfNull(seed);
        return Find(seed.Name) is { } entry
            ? entry.Create(entry.Name.EndsWith(':') ? seed with { Argument = seed.Name[entry.Name.Length..] } : seed)
            : new ClientPreview();
    }

    private static PreviewEntry? Find(string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        for (int i = 0; i < All.Count; i++)
        {
            if (All[i].Names(value))
            {
                return All[i];
            }
        }

        return null;
    }
}

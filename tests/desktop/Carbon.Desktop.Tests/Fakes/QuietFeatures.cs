// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.App.Abstractions.World.Activities;
using Carbon.App.Abstractions.World.Activities.Runs;
using Carbon.App.Abstractions.World.Combat;
using Carbon.App.Abstractions.World.Economy;
using Carbon.App.Abstractions.World.Exploration;
using Carbon.App.Abstractions.World.Ports;
using Carbon.App.Abstractions.World.Social;
using Carbon.App.Abstractions.World.Views;
using Carbon.Contracts.Entities.Death;
using Carbon.Contracts.Entities.Duels;
using Carbon.Contracts.Items.Forge;
using Carbon.Economy.Seasons;
using Carbon.Progression.Achievements;
using Carbon.Progression.Quests;

namespace Carbon.Desktop.Tests.Fakes;

/// <summary>
/// The features of a world in which nothing happens, for a double to hand out where its test sets none up. It records
/// nothing and allocates nothing, so a test that counts allocations can draw with it.
/// </summary>
internal sealed class QuietFeatures :
    IFishingSession,
    IFarmingSession,
    ITreasureSession,
    IDefenceSession,
    IHazardSessions,
    IDuelSession,
    ILightningSession,
    IChargeSession,
    IWorldBossSession,
    IDeathSession,
    ISeasonSession,
    IQuestSession,
    IPetSession,
    ICodexSession,
    IBountySession,
    IAchievementSession,
    IForgeSession,
    ILuckyWheelSession,
    IRiftSession,
    ITowerSession,
    ITravelSession,
    IHeroSleep
{
    public static QuietFeatures Instance { get; } = new();

    FishingView IFishingSession.View => default;

    FishFightView IFishingSession.Fight => default;

    void IFishingSession.Advance(float seconds, bool held)
    {
    }

    FarmPlotStore? IFarmingSession.Plots => null;

    bool IFarmingSession.TryPlant(int tileX, int tileY) => false;
    bool IFarmingSession.TryWater(int tileX, int tileY) => false;
    bool IFarmingSession.TryHarvest(int tileX, int tileY) => false;
    bool IFarmingSession.TryClearPlot(int tileX, int tileY) => false;

    TreasureView ITreasureSession.View => default;

    bool ITreasureSession.TryDig() => false;

    bool ITreasureSession.TryGiveUp() => false;

    DefenceView IDefenceSession.View => default;

    DuelView? IDuelSession.Current => null;

    (DuelResult Result, ulong OpponentNetworkId, DateTimeOffset At) IDuelSession.LastEnd => default;

    bool IDuelSession.TryInvite(ulong targetNetworkId) => false;

    bool IDuelSession.TryAccept(ulong challengerNetworkId) => false;

    bool IDuelSession.TryDecline(ulong challengerNetworkId) => false;

    bool IDuelSession.TryForfeit() => false;

    ILightningSession IHazardSessions.Lightning => this;

    IChargeSession IHazardSessions.Charges => this;

    int ILightningSession.Copy(Span<LightningView> destination) => 0;

    (uint Count, Vector2 Position) ILightningSession.Landed() => default;

    bool IChargeSession.IsOwnBurning => false;

    void IChargeSession.Thrown(Vector2 from)
    {
    }

    int IChargeSession.Copy(Span<ChargeView> destination) => 0;

    WorldBossView IWorldBossSession.View => default;

    DeathView? IDeathSession.View => null;

    bool IDeathSession.IsDown => false;

    bool IDeathSession.IsRespawnPending => false;

    bool IDeathSession.TryRequestRespawn(RespawnMode mode) => false;

    bool IDeathSession.IsLookingOn => false;

    bool IDeathSession.LookOn() => false;

    int IDeathSession.EndedOnDay => 0;

    SeasonView ISeasonSession.View => default;

    FestivalCatalog ISeasonSession.Festivals => FestivalCatalog.Embedded;

    int ISeasonSession.CopyFireworks(Span<FireworkView> destination) => 0;

    bool ISeasonSession.TryExchange(ulong keeperNetworkId, ushort itemId, ushort quantity) => false;

    QuestView IQuestSession.View => default;

    QuestCatalog IQuestSession.Catalog => QuestCatalog.Embedded;

    bool IQuestSession.IsGoalNpc(ushort archetypeId) => false;

    bool IQuestSession.TryGetMarker(out QuestMarker marker)
    {
        marker = default;
        return false;
    }

    bool IQuestSession.TryAccept() => false;

    bool IQuestSession.TryTurnIn(ulong npcNetworkId, byte answer) => false;

    bool IQuestSession.TryTrack(bool tracked) => false;

    bool IQuestSession.TrySkip() => false;

    PetView IPetSession.View => PetView.Empty;

    bool IPetSession.TrySummon(byte slot) => false;

    bool IPetSession.TryDismiss() => false;

    bool IPetSession.TryFeed(byte slot, byte bagSlot) => false;

    bool IPetSession.TryRelease(byte slot) => false;

    CodexView ICodexSession.View => CodexView.Empty;

    BountyBoardView IBountySession.Board => BountyBoardView.Empty;

    int? IBountySession.ClockDay => null;

    float? IBountySession.ClockHour => null;

    bool IBountySession.TryQuery() => false;

    bool IBountySession.TryAccept(byte slotIndex, int tileX, int tileY) => false;

    bool IBountySession.TryClaim(byte slotIndex, int tileX, int tileY) => false;

    bool IBountySession.TryAbandon(byte slotIndex, int tileX, int tileY) => false;

    void IBountySession.AskAbandon(byte? slotIndex)
    {
    }

    AchievementView IAchievementSession.View => AchievementView.Empty;

    AchievementCatalog IAchievementSession.Catalog => AchievementCatalog.Embedded;

    string IAchievementSession.GetTitle(string playerName) => string.Empty;

    void IAchievementSession.RefreshAchievements()
    {
    }

    void IAchievementSession.SelectTitle(string titleId)
    {
    }

    bool IAchievementSession.TryTakeEarnedAchievement(out string achievementId)
    {
        achievementId = string.Empty;
        return false;
    }

    bool IForgeSession.TryUpgrade(ushort slotIndex, ushort protectionItemId, byte attempts) => false;

    ForgeSeriesView IForgeSession.LastSeries => ForgeSeriesView.None;

    bool IForgeSession.TryDrill(ushort slotIndex, byte attempts) => false;

    DrillSeriesView IForgeSession.LastDrill => DrillSeriesView.None;

    uint IForgeSession.DrillResultSerial => 0U;

    bool IForgeSession.TryEnchant(ushort slotIndex, ushort scrollItemId) => false;
    bool IForgeSession.TryCleanse(ushort slotIndex, ushort scrollItemId, byte lineIndex) => false;
    bool IForgeSession.TryReroll(ushort slotIndex, ushort scrollItemId, byte lineIndex) => false;

    bool IForgeSession.TrySetGem(ushort slotIndex, byte socketIndex, ushort gemSlotIndex) => false;
    bool IForgeSession.TryRemoveGem(ushort slotIndex, byte socketIndex) => false;
    bool IForgeSession.TryCutGem(ushort slotIndex) => false;
    bool IForgeSession.TryCombineGems(ushort slotIndex) => false;

    bool IForgeSession.TryCombineAllGems(Carbon.Items.Containers.GemKind kind) => false;

    float IForgeSession.FeedbackTimer => 0f;

    EnhancementOutcome IForgeSession.LastOutcome => EnhancementOutcome.None;

    byte IForgeSession.LastNewLevel => 0;

    uint IForgeSession.ForgeResultSerial => 0U;

    EnchantOutcomeView IForgeSession.LastEnchantResult => default;

    uint IForgeSession.EnchantResultSerial => 0U;

    bool ILuckyWheelSession.TrySpin(ulong npcNetworkId, byte spinCount) => false;

    LuckyWheelOutcomeView ILuckyWheelSession.LastResult => default;

    bool ILuckyWheelSession.IsPending => false;

    uint ILuckyWheelSession.ResultSerial => 0U;

    RiftView IRiftSession.View => default;

    bool IRiftSession.TryView(ulong npcNetworkId) => false;

    bool IRiftSession.TryOpen(ulong npcNetworkId, byte tier) => false;

    bool IRiftSession.TryAnswer(bool accept) => false;

    bool IRiftSession.TryLeave() => false;

    TowerView ITowerSession.View => default;

    bool ITowerSession.TryView(ulong npcNetworkId) => false;

    bool ITowerSession.TryEnter(ulong npcNetworkId, ushort floor) => false;

    bool ITowerSession.TryLeave() => false;

    bool ITowerSession.TryClaimReward(ulong npcNetworkId) => false;

    bool ITowerSession.TryStartNextFloor() => false;

    NightSleepView IHeroSleep.Night => default;

    bool IHeroSleep.TrySleep() => false;

    WaystoneView ITravelSession.Waystones => default;

    ShrineView ITravelSession.Shrines => default;

    JourneyView ITravelSession.Journey => default;

    bool ITravelSession.TryListWaystones(int tileX, int tileY) => false;

    bool ITravelSession.TryRenameWaystone(int tileX, int tileY, string name) => false;

    bool ITravelSession.TryPray(int tileX, int tileY) => false;
}

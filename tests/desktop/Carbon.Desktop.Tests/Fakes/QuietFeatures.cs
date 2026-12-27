// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.World.Travel;
using Carbon.Desktop.Abstractions.World.Towers;
using Carbon.Desktop.Abstractions.World.Rifts;
using Carbon.Desktop.Abstractions.World.Crafting;
using Carbon.Contracts.Adventures.Quests;
using Carbon.Contracts.Adventures.Rifts;
using Carbon.Contracts.Adventures.Towers;
using Carbon.Contracts.Entities.Death;
using Carbon.Contracts.Items.Forge;
using Carbon.Contracts.Maps.Farming;
using Carbon.Contracts.Maps.Travel;
using Carbon.Desktop.Abstractions.World.Seasons;
using Carbon.Desktop.Abstractions.World.Quests;
using Carbon.Desktop.Abstractions.World.Pets;
using Carbon.Desktop.Abstractions.World.Codex;
using Carbon.Desktop.Abstractions.World.Bounties;
using Carbon.Desktop.Abstractions.World.Achievements;
using Carbon.Progression.Achievements;
using Carbon.Progression.Quests;
using Carbon.Economy.Seasons;
using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Abstractions.World.Bosses;
using Carbon.Desktop.Abstractions.World.Defence;
using Carbon.Desktop.Abstractions.World.Farming;
using Carbon.Desktop.Abstractions.World.Fishing;
using Carbon.Desktop.Abstractions.World.Lightning;
using Carbon.Desktop.Abstractions.World.Treasure;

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
    ILightningSession,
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
    ITravelSession
{
    public static QuietFeatures Instance { get; } = new();

    FishingView IFishingSession.View => default;

    FarmPlotStore? IFarmingSession.Plots => null;

    bool IFarmingSession.TryFarm(FarmActionKind action, int tileX, int tileY) => false;

    TreasureView ITreasureSession.View => default;

    bool ITreasureSession.TryDig() => false;

    bool ITreasureSession.TryGiveUp() => false;

    DefenceView IDefenceSession.View => default;

    int ILightningSession.Copy(Span<LightningView> destination) => 0;

    (uint Count, Vector2 Position) ILightningSession.Landed() => default;

    WorldBossView IWorldBossSession.View => default;

    DeathView? IDeathSession.View => null;

    bool IDeathSession.IsRespawnPending => false;

    bool IDeathSession.TryRequestRespawn(RespawnMode mode) => false;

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

    bool IQuestSession.TrySend(QuestAction action, ulong npcNetworkId, bool tracked) => false;

    PetView IPetSession.View => PetView.Empty;

    bool IPetSession.TrySummon(byte slot) => false;

    bool IPetSession.TryDismiss() => false;

    bool IPetSession.TryFeed(byte slot, byte bagSlot) => false;

    bool IPetSession.TryRelease(byte slot) => false;

    CodexView ICodexSession.View => CodexView.Empty;

    BountyBoardView IBountySession.Board => BountyBoardView.Empty;

    int? IBountySession.ClockDay => null;

    float? IBountySession.ClockHour => null;

    bool IBountySession.TryQuery(int tileX, int tileY) => false;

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

    bool IForgeSession.TryEnchant(ushort slotIndex, EnchantAction action, ushort scrollItemId, byte lineIndex) => false;

    bool IForgeSession.TrySocket(SocketAction action, ushort slotIndex, byte socketIndex, ushort gemSlotIndex) => false;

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

    bool IRiftSession.TrySend(RiftAction action, ulong npcNetworkId, byte tier) => false;

    TowerView ITowerSession.View => default;

    bool ITowerSession.TrySend(TowerAction action, ulong npcNetworkId, byte floor) => false;

    WaystoneView ITravelSession.Waystones => default;

    ShrineView ITravelSession.Shrines => default;

    JourneyView ITravelSession.Journey => default;

    bool ITravelSession.TrySendWaystoneCommand(WaystoneCommandKind kind, int tileX, int tileY, string name) => false;

    bool ITravelSession.TryPray(int tileX, int tileY) => false;
}

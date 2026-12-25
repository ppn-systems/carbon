// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Items;
using Carbon.Desktop.Abstractions.World.Seasons;
using Carbon.Desktop.Abstractions.World.Quests;
using Carbon.Desktop.Abstractions.World.Pets;
using Carbon.Desktop.Abstractions.World.Codex;
using Carbon.Desktop.Abstractions.World.Bounties;
using Carbon.Desktop.Abstractions.World.Achievements;
using Carbon.Progression.Achievements;
using Carbon.Progression.Quests;
using Carbon.Economy.Seasons;
using Carbon.Contracts.Entities;
using System;
using System.Numerics;
using Carbon.Contracts.Maps;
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
    IAchievementSession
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

    bool IPetSession.TrySend(PetAction action, byte slot, byte bagSlot) => false;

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
}

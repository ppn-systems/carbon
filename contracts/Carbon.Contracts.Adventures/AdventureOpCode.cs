// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Contracts.Adventures;

/// <summary>
/// Opcodes of the adventure module, band <c>0x6000-0x6FFF</c> (ADR-191 D2): a request is even, the packet that answers only it is the
/// request + 1, and everything else the server sends starts at the band + <c>0x800</c>.
/// </summary>
public static class AdventureOpCode
{
    // ── Bounties ────────────────────────────────────────────────────────────────
    // The daily bounty board.

    // 0x6000 retired: it was BountyBoardAction.

    /// <summary>C2S: ask for the daily bounty board; answered with <see cref="BountyBoardReply"/>.</summary>
    public const ushort ListBounties = 0x6002;

    /// <summary>C2S: accept a bounty contract; answered with <see cref="BountyBoardReply"/>.</summary>
    public const ushort AcceptBounty = 0x6004;

    /// <summary>C2S: claim the pay of a bounty contract; answered with <see cref="BountyBoardReply"/>.</summary>
    public const ushort ClaimBounty = 0x6006;

    /// <summary>C2S: give a bounty contract up; answered with <see cref="BountyBoardReply"/>.</summary>
    public const ushort AbandonBounty = 0x6008;

    // 0x6001 retired: it was BountyBoardReply.

    /// <summary>S2C: the player's daily bounty board contracts and progress, the answer to the four bounty requests.</summary>
    public const ushort BountyBoardReply = 0x6800;

    // ── Quests ──────────────────────────────────────────────────────────────────
    // The quest chain.

    // 0x6020 retired: it was QuestCommand.

    /// <summary>C2S: accept the current quest; answered with <c>MutationResult</c>.</summary>
    public const ushort AcceptQuest = 0x6022;

    /// <summary>C2S: turn the finished quest in; answered with <c>MutationResult</c>.</summary>
    public const ushort TurnInQuest = 0x6024;

    /// <summary>C2S: show or hide the quest on the tracker; answered with <c>MutationResult</c>.</summary>
    public const ushort TrackQuest = 0x6026;

    /// <summary>C2S: skip the current quest; answered with <c>MutationResult</c>.</summary>
    public const ushort SkipQuest = 0x6028;

    /// <summary>S2C: the state of the player's own quest chain.</summary>
    public const ushort QuestChangedEvent = 0x6820;

    // ── Codex ───────────────────────────────────────────────────────────────────
    // What a character has found and felled.

    /// <summary>S2C: full character codex and unlocked Tier-3 drops snapshot.</summary>
    public const ushort CodexChangedEvent = 0x6840;

    /// <summary>S2C: live progress delta (kill, biome, or item discovery) and Tier-3 drops when unlocked.</summary>
    public const ushort CodexProgressedEvent = 0x6841;

    // ── Achievements ────────────────────────────────────────────────────────────
    // Achievements and the titles they give.

    // 0x6060 retired: it was AchievementCommand.

    /// <summary>C2S: ask for achievement progress (ADR-108).</summary>
    public const ushort ListAchievements = 0x6062;

    /// <summary>C2S: choose the title shown (ADR-108).</summary>
    public const ushort SelectTitle = 0x6064;

    /// <summary>The receiver's achievement progress (ADR-108).</summary>
    public const ushort AchievementsChangedEvent = 0x6860;

    /// <summary>Titles shown beside player names (ADR-108).</summary>
    public const ushort PlayerTitlesChangedEvent = 0x6861;

    // ── Fishing ─────────────────────────────────────────────────────────────────
    // Casting and reeling.

    /// <summary>C2S: cast the held rod at a water tile; answered with <c>MutationResult</c>, then <see cref="FishingChangedEvent"/> pushes.</summary>
    public const ushort CastFishingRod = 0x6080;

    /// <summary>C2S: reel in the running cast; answered with <c>MutationResult</c>, then a <see cref="FishingChangedEvent"/> push.</summary>
    public const ushort ReelFishingLine = 0x6082;

    /// <summary>C2S: the next steps of the contest on the line (ADR-208); answered with <c>MutationResult</c>.</summary>
    public const ushort PlayFishFight = 0x6084;

    /// <summary>S2C: the state of the player's own cast.</summary>
    public const ushort FishingChangedEvent = 0x6880;

    /// <summary>S2C: what others see of a player's cast (ADR-153).</summary>
    public const ushort AnglerSeenEvent = 0x6881;

    /// <summary>S2C: the start of the contest after a strike in time (ADR-208).</summary>
    public const ushort FishFightStartedEvent = 0x6882;

    // ── Treasure ────────────────────────────────────────────────────────────────
    // Treasure maps.

    // 0x60A0 retired: it was TreasureDig.

    /// <summary>C2S: dig where the player stands; answered with <c>MutationResult</c>, then <see cref="TreasureChangedEvent"/> pushes.</summary>
    public const ushort DigTreasure = 0x60A2;

    /// <summary>C2S: give the treasure hunt up; answered with <c>MutationResult</c>, then a <see cref="TreasureChangedEvent"/> push.</summary>
    public const ushort AbandonTreasureHunt = 0x60A4;

    /// <summary>S2C: the state of the player's own treasure hunt.</summary>
    public const ushort TreasureChangedEvent = 0x68A0;

    // ── Seasons ─────────────────────────────────────────────────────────────────
    // The exchange of a season's tokens.

    /// <summary>Client trades event tokens at the festival keeper.</summary>
    public const ushort ExchangeSeasonTokens = 0x60C0;

    // ── LuckyWheel ──────────────────────────────────────────────────────────────
    // The lucky wheel of the fortune teller.

    /// <summary>C2S: spin the Fortune Teller's Lucky Wheel once or 10 times; answered with <see cref="SpinLuckyWheelReply"/>.</summary>
    public const ushort SpinLuckyWheel = 0x60E0;

    /// <summary>S2C: outcome and server-rolled wedge indices for <see cref="SpinLuckyWheel"/>.</summary>
    public const ushort SpinLuckyWheelReply = 0x60E1;

    // ── Rifts ───────────────────────────────────────────────────────────────────
    // Rifts for a party or for one.

    // 0x6100 retired: it was RiftCommand.

    /// <summary>C2S: ask the Rift Keeper for the record and offer; answered with <see cref="RiftChangedEvent"/>.</summary>
    public const ushort ViewRift = 0x6102;

    /// <summary>C2S: offer the party a rift; answered with <see cref="RiftChangedEvent"/>.</summary>
    public const ushort OpenRift = 0x6104;

    /// <summary>C2S: accept or decline a rift offer; answered with <see cref="RiftChangedEvent"/>.</summary>
    public const ushort AnswerRift = 0x6106;

    /// <summary>C2S: leave the rift; answered with <see cref="RiftChangedEvent"/>.</summary>
    public const ushort LeaveRift = 0x6108;

    /// <summary>S2C: the state of the player's rift offer or run.</summary>
    public const ushort RiftChangedEvent = 0x6900;

    // ── Towers ──────────────────────────────────────────────────────────────────
    // The challenge tower.

    // 0x6120 retired: it was TowerCommand.

    /// <summary>C2S: ask for tower progress and rewards; answered with <see cref="TowerChangedEvent"/>.</summary>
    public const ushort ViewTower = 0x6122;

    /// <summary>C2S: start a tower run; answered with <see cref="TowerChangedEvent"/>.</summary>
    public const ushort EnterTower = 0x6124;

    /// <summary>C2S: leave the tower run; answered with <see cref="TowerChangedEvent"/>.</summary>
    public const ushort LeaveTower = 0x6126;

    /// <summary>C2S: take what waits at the Tower Keeper; answered with <see cref="TowerChangedEvent"/>.</summary>
    public const ushort ClaimTowerReward = 0x6128;

    /// <summary>C2S: end the rest between two floors; answered with <see cref="TowerChangedEvent"/>.</summary>
    public const ushort StartNextTowerFloor = 0x612A;

    /// <summary>S2C: tower progress and the state of the own run.</summary>
    public const ushort TowerChangedEvent = 0x6920;

    // ── Defence ─────────────────────────────────────────────────────────────────
    // Defending a base.

    /// <summary>S2C: the state of a base defence battle, or why it did not start (ADR-096).</summary>
    public const ushort DefenceChangedEvent = 0x6940;

    // ── WorldBosses ─────────────────────────────────────────────────────────────
    // The scheduled world boss.

    /// <summary>Server replicates the scheduled world boss and the receiver's contribution to it (ADR-102).</summary>
    public const ushort WorldBossChangedEvent = 0x6960;
}

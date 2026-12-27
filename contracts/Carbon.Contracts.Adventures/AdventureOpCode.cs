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

    /// <summary>C2S: query, accept, claim, or abandon a daily bounty contract; answered with <see cref="BountyBoardReply"/>.</summary>
    public const ushort BountyBoardAction = 0x6000;

    /// <summary>S2C: the player's daily bounty board contracts and progress.</summary>
    public const ushort BountyBoardReply = 0x6001;

    // ── Quests ──────────────────────────────────────────────────────────────────
    // The quest chain.

    /// <summary>C2S: accept, turn in or track the current quest; answered with <c>MutationResultEvent</c>.</summary>
    public const ushort QuestCommand = 0x6020;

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

    /// <summary>Ask for achievement progress or choose the shown title (ADR-108).</summary>
    public const ushort AchievementCommand = 0x6060;

    /// <summary>The receiver's achievement progress (ADR-108).</summary>
    public const ushort AchievementsChangedEvent = 0x6860;

    /// <summary>Titles shown beside player names (ADR-108).</summary>
    public const ushort PlayerTitlesChangedEvent = 0x6861;

    // ── Fishing ─────────────────────────────────────────────────────────────────
    // Casting and reeling.

    /// <summary>C2S: cast the held rod at a water tile; answered with <c>MutationResultEvent</c>, then <see cref="FishingChangedEvent"/> pushes.</summary>
    public const ushort CastFishingRod = 0x6080;

    /// <summary>C2S: reel in the running cast; answered with <c>MutationResultEvent</c>, then a <see cref="FishingChangedEvent"/> push.</summary>
    public const ushort ReelFishingLine = 0x6082;

    /// <summary>S2C: the state of the player's own cast.</summary>
    public const ushort FishingChangedEvent = 0x6880;

    /// <summary>S2C: what others see of a player's cast (ADR-153).</summary>
    public const ushort AnglerSeenEvent = 0x6881;

    // ── Treasure ────────────────────────────────────────────────────────────────
    // Treasure maps.

    /// <summary>C2S: dig where the player stands, or give the hunt up; answered with <c>MutationResultEvent</c>, then <see cref="TreasureChangedEvent"/> pushes.</summary>
    public const ushort TreasureDig = 0x60A0;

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

    /// <summary>C2S: ask about, open, answer or leave a rift; answered with <see cref="RiftChangedEvent"/>.</summary>
    public const ushort RiftCommand = 0x6100;

    /// <summary>S2C: the state of the player's rift offer or run.</summary>
    public const ushort RiftChangedEvent = 0x6900;

    // ── Towers ──────────────────────────────────────────────────────────────────
    // The challenge tower.

    /// <summary>C2S: query, enter, leave or claim from the challenge tower; answered with <see cref="TowerChangedEvent"/>.</summary>
    public const ushort TowerCommand = 0x6120;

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

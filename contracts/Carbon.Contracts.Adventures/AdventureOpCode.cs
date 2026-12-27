// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Contracts.Adventures;

/// <summary>Opcodes of the Adventures module.</summary>
public static class AdventureOpCode
{
    /// <summary>C2S: query, accept, claim, or abandon a daily bounty contract; answered with <see cref="BountyStatus"/>.</summary>
    public const ushort BountyAction = 0x40E0;

    /// <summary>S2C: the player's daily bounty board contracts and progress.</summary>
    public const ushort BountyStatus = 0x40E4;

    /// <summary>C2S: accept, turn in or track the current quest; answered with <c>MutationResult</c>.</summary>
    public const ushort QuestCommand = 0x408C;

    /// <summary>S2C: the state of the player's own quest chain.</summary>
    public const ushort QuestStatus = 0x408D;

    /// <summary>S2C: full character codex and unlocked Tier-3 drops snapshot.</summary>
    public const ushort CodexStatus = 0x40EC;

    /// <summary>S2C: live progress delta (kill, biome, or item discovery) and Tier-3 drops when unlocked.</summary>
    public const ushort CodexProgress = 0x40ED;

    /// <summary>C2S: cast the held rod at a water tile; answered with <c>MutationResult</c>, then <see cref="FishingStatus"/> pushes.</summary>
    public const ushort FishingCast = 0x40F8;

    /// <summary>C2S: reel in the running cast; answered with <c>MutationResult</c>, then a <see cref="FishingStatus"/> push.</summary>
    public const ushort FishingReel = 0x40F9;

    /// <summary>S2C: the state of the player's own cast.</summary>
    public const ushort FishingStatus = 0x40FC;

    /// <summary>S2C: what others see of a player's cast (ADR-153).</summary>
    public const ushort AnglerSeen = 0x40FD;

    /// <summary>C2S: dig where the player stands, or give the hunt up; answered with <c>MutationResult</c>, then <see cref="TreasureStatus"/> pushes.</summary>
    public const ushort TreasureDig = 0x4070;

    /// <summary>S2C: the state of the player's own treasure hunt.</summary>
    public const ushort TreasureStatus = 0x4074;

    /// <summary>Client trades event tokens at the festival keeper.</summary>
    public const ushort SeasonExchange = 0x4076;

    /// <summary>C2S: spin the Fortune Teller's Lucky Wheel once or 10 times; answered with <see cref="LuckyWheelSpinResult"/>.</summary>
    public const ushort LuckyWheelSpinRequest = 0x40F0;

    /// <summary>S2C: outcome and server-rolled wedge indices for <see cref="LuckyWheelSpinRequest"/>.</summary>
    public const ushort LuckyWheelSpinResult = 0x40F1;

    /// <summary>C2S: ask about, open, answer or leave a rift; answered with <see cref="RiftStatus"/>.</summary>
    public const ushort RiftCommand = 0x4084;

    /// <summary>S2C: the state of the player's rift offer or run.</summary>
    public const ushort RiftStatus = 0x4085;

    /// <summary>C2S: query, enter, leave or claim from the challenge tower; answered with <see cref="TowerStatus"/>.</summary>
    public const ushort TowerCommand = 0x40D8;

    /// <summary>S2C: tower progress and the state of the own run.</summary>
    public const ushort TowerStatus = 0x40DC;

    /// <summary>S2C: the state of a base defence battle, or why it did not start (ADR-096).</summary>
    public const ushort DefenceStatus = 0x40A8;

    /// <summary>Ask for achievement progress or choose the shown title (ADR-108).</summary>
    public const ushort AchievementCommand = 0x500B;

    /// <summary>The receiver's achievement progress (ADR-108).</summary>
    public const ushort AchievementStatus = 0x5022;

    /// <summary>Titles shown beside player names (ADR-108).</summary>
    public const ushort PlayerTitleSync = 0x5023;

    /// <summary>Server replicates the scheduled world boss and the receiver's contribution to it (ADR-102).</summary>
    public const ushort WorldBossStatus = 0x1137;
}

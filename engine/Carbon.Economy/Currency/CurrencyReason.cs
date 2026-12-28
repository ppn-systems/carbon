// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Economy.Currency;

/// <summary>
/// Audit reason attached to every currency mutation; classifies faucets (credits) and sinks (debits).
/// Values are stable (append, never renumber; 12 is retired and not reused).
/// </summary>
public enum CurrencyReason : byte
{
    /// <summary>Unspecified.</summary>
    None = 0,

    /// <summary>Faucet: monster kill loot.</summary>
    MonsterLoot = 1,

    /// <summary>Faucet: mining or harvesting loot.</summary>
    GatherLoot = 2,

    /// <summary>Faucet: player sold items to an NPC vendor.</summary>
    VendorSale = 3,

    /// <summary>Sink: player bought items from an NPC vendor.</summary>
    VendorPurchase = 4,

    /// <summary>Sink: equipment repair.</summary>
    Repair = 5,

    /// <summary>Sink: crafting station fee.</summary>
    CraftingFee = 6,

    /// <summary>Neutral: player-to-player transfer.</summary>
    Trade = 7,

    /// <summary>Faucet: quest reward.</summary>
    QuestReward = 8,

    /// <summary>Administrative correction.</summary>
    Admin = 9,

    /// <summary>Refund of a previous debit.</summary>
    Refund = 10,

    /// <summary>Gold fee for a forge enhancement attempt (ADR-024).</summary>
    Enhancement = 11,

    /// <summary>Neutral: gold a dying player dropped (debited at death, credited to whoever picks the pile up; ADR-031).</summary>
    DeathDrop = 13,

    /// <summary>Sink: diamond spent to revive immediately at the death location.</summary>
    InPlaceRevive = 14,

    /// <summary>Sink: gold fee of an enchant, cleanse or reroll at the Enchanting panel (ADR-052).</summary>
    Enchanting = 15,

    /// <summary>Sink: diamond fee of a World chat line (ADR-058).</summary>
    ChatFee = 16,

    /// <summary>Sink: gold paid to found a guild (ADR-060).</summary>
    GuildCreate = 17,

    /// <summary>Sink: diamonds spent to skip timed skill training at a Skill Master NPC (ADR-080).</summary>
    SkillTrainingSkip = 18,

    /// <summary>Faucet: gold or diamonds won on the Lucky Wheel (ADR-082).</summary>
    LuckyWheel = 19,

    /// <summary>Sink: gold donated to a guild and destroyed (ADR-085).</summary>
    GuildDonation = 20,

    /// <summary>Sink: listing fee of the auction house (ADR-086).</summary>
    AuctionFee = 21,

    /// <summary>Gold of an auction sale: the buyer's price, and the seller's proceeds (ADR-086).</summary>
    AuctionSale = 22,

    /// <summary>Faucet: gold of a found treasure (ADR-088).</summary>
    Treasure = 23,

    /// <summary>Sink: gold fee to drill a socket or to insert or remove a gem (ADR-093 D4, ADR-197 D6).</summary>
    Socketing = 24,

    /// <summary>Faucet: weekly challenge tower milestone reward (ADR-095).</summary>
    Tower = 25,

    /// <summary>The reward of a cleared party rift (ADR-106 D6).</summary>
    Rift = 28,

    /// <summary>Gold from the guard post of a won base defence battle (ADR-096).</summary>
    Defence = 26,

    /// <summary>Faucet: a share of a defeated world boss (ADR-102).</summary>
    WorldBoss = 27,

    /// <summary>Faucet: reward of a quest of the chain (ADR-107 D5).</summary>
    Quest = 29,

    /// <summary>Sink: postage of a letter (ADR-110 D3).</summary>
    MailPostage = 30,

    /// <summary>Neutral: a member's part of a monster gold pile another member picked up (ADR-101 D5).</summary>
    PartyShare = 31,

    /// <summary>Gold attached to a letter: the sender's debit and the recipient's credit (ADR-110 D3).</summary>
    Mail = 32,

    /// <summary>Faucet: gold of the old chest of a freed outpost (ADR-205 D9).</summary>
    Outpost = 33,
}

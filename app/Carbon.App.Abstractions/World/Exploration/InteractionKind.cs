// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.App.Abstractions.World.Exploration;

/// <summary>What the interact key does to a target. Append only.</summary>
public enum InteractionKind : byte
{
    /// <summary>Nothing in reach.</summary>
    None = 0,

    /// <summary>Pick up a ground loot drop.</summary>
    PickUp = 1,

    /// <summary>Talk to a trader (opens the trade window).</summary>
    Trade = 2,

    /// <summary>Open a closed door.</summary>
    OpenDoor = 3,

    /// <summary>Close an open door.</summary>
    CloseDoor = 4,

    /// <summary>Use a forge (an anvil, or a forge artisan who does not trade).</summary>
    Forge = 5,

    /// <summary>Board a world portal or Skyhaven airship balloon (ADR-050).</summary>
    Portal = 6,

    /// <summary>Open a furnace window (ADR-053).</summary>
    Furnace = 7,

    /// <summary>Open a storage chest window (ADR-072).</summary>
    Chest = 8,

    /// <summary>Descend into a subterranean cavern via a cave entrance (ADR-076).</summary>
    EnterCave = 9,

    /// <summary>Climb out of a subterranean cavern back to the Overworld (ADR-076).</summary>
    ExitCave = 10,

    /// <summary>Attune to a waystone for fast travel (ADR-077).</summary>
    Waystone = 11,

    /// <summary>Inspect the daily bounty board (ADR-077).</summary>
    BountyBoard = 12,

    /// <summary>Train skills or browse the tome shop at a Skill Master NPC (ADR-080).</summary>
    SkillMaster = 13,

    /// <summary>Spin the multi-prize Lucky Wheel at a Fortune Teller NPC (ADR-082).</summary>
    LuckyWheel = 14,

    /// <summary>Open the guild vault at the guild chest (ADR-085).</summary>
    GuildVault = 15,

    /// <summary>Open the challenge tower window at a Tower Keeper NPC (ADR-095).</summary>
    Tower = 16,

    /// <summary>Open the festival shop at the festival keeper (ADR-109).</summary>
    Festival = 24,

    /// <summary>Talk to the auctioneer (ADR-086).</summary>
    Auction,

    /// <summary>Talk to a quest giver, or to the NPC the quest asks for (ADR-107).</summary>
    Quest,

    /// <summary>Open the mailbox (ADR-110).</summary>
    Mailbox,

    /// <summary>Plant the held seed (ADR-103).</summary>
    FarmPlant = 19,

    /// <summary>Water a farm plot.</summary>
    FarmWater = 20,

    /// <summary>Fill the watering can.</summary>
    FarmFill = 21,

    /// <summary>Harvest a ripe plot.</summary>
    FarmHarvest = 22,

    /// <summary>Pull up a crop with the hoe.</summary>
    FarmClear = 23,

    /// <summary>Open the party rift window at a Rift Keeper NPC (ADR-106).</summary>
    Rift = 17,

    /// <summary>A ground drop the bag has no room for.</summary>
    PickUpFull = 28,

    /// <summary>Pray at an ancient shrine (ADR-126).</summary>
    Shrine = 29,

    /// <summary>Craft at a workbench.</summary>
    Craft = 30,

    /// <summary>Cook at a stove, campfire or cooking pot.</summary>
    Cook = 31,

    /// <summary>Brew at an alchemy bench.</summary>
    Brew = 32,

    /// <summary>Read the board of a wayfarer inn (ADR-212).</summary>
    InnBoard = 33,

    /// <summary>Go down the deep shaft of a mine to the underworld (ADR-227).</summary>
    DescendShaft = 34,

    /// <summary>Climb an ascent of the underworld into its mine (ADR-227).</summary>
    ClimbAscent = 35,
}

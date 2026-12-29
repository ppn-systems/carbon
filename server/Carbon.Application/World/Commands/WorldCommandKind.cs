// Copyright (c) 2026 PPN Systems. All rights reserved.


namespace Carbon.Application.World.Commands;

/// <summary>Kind of a tick-queued world command (ADR-017).</summary>
internal enum WorldCommandKind : byte
{
    /// <summary>Harvest or damage the prop on a tile.</summary>
    HarvestProp = 1,

    /// <summary>Place a construction blueprint.</summary>
    PlaceStructure = 2,

    /// <summary>Cancel a blueprint or start deconstructing a structure.</summary>
    DemolishStructure = 3,

    /// <summary>Open or close a door.</summary>
    ToggleDoor = 4,

    /// <summary>Start resting (<c>Arg0</c> = 1) or stand up (<c>Arg0</c> = 0) (ADR-018).</summary>
    SetResting = 5,

    /// <summary>Place a batch of construction blueprints (<see cref="WorldCommand.Payload"/> holds <c>(int X, int Y)[]</c>).</summary>
    PlaceStructureBatch = 6,

    /// <summary>Repair a damaged completed structure on the tile.</summary>
    RepairStructure = 7,

    /// <summary>Uninstall a minifiable completed structure on the tile.</summary>
    UninstallStructure = 8,

    /// <summary>Marks or clears a tile as an open-sky no-roof zone (<c>Arg0</c> = 1 for no-roof).</summary>
    ToggleNoRoof = 9,

    /// <summary>Grants or revokes shared build/door access for <see cref="WorldCommand.Payload"/> character name (<c>Arg0</c> = 1 to grant).</summary>
    UpdateBuildPermission = 18,

    /// <summary>Select the active hotbar slot (<c>Arg0</c> = slot).</summary>
    SelectHotbarSlot = 10,

    /// <summary>Craft a recipe (<c>Arg0</c> = recipe id, <c>Arg1</c> = quantity).</summary>
    CraftRecipe = 11,

    /// <summary>Move, swap, merge or equip a slot (<c>Arg0</c> = from, <c>Arg1</c> = to, <c>Arg3</c> = expected item id).</summary>
    MoveInventorySlot = 12,

    /// <summary>Enhance the item in a slot (<c>Arg0</c> = slot).</summary>
    UpgradeInventoryItem = 13,

    /// <summary>Drop items from a slot (<c>Arg0</c> = slot, <c>Arg2</c> = quantity, <c>Arg3</c> = expected item id).</summary>
    DropInventoryItem = 14,

    /// <summary>Split part of a bag stack (<c>Arg0</c> = from, <c>Arg1</c> = to, <c>Arg2</c> = quantity, <c>Arg3</c> = expected item id; ADR-020).</summary>
    SplitInventorySlot = 15,

    /// <summary>Merge and sort the backpack (ADR-020).</summary>
    SortInventory = 16,

    /// <summary>Destroy items in a slot (<c>Arg0</c> = slot, <c>Arg2</c> = quantity, <c>Arg3</c> = expected item id; ADR-020).</summary>
    DestroyInventoryItem = 17,

    // 20 and 21 were VendorBuy / VendorSell (ADR-038).

    /// <summary>Repair one item (ADR-028): <c>Arg0</c> = slot, <c>Arg1</c> = expected item, <c>Arg2</c> = steps, <c>Arg3</c> = venue.</summary>
    RepairItem = 22,

    /// <summary>
    /// Enchanting panel action (ADR-052): <c>Arg0</c> = slot, <c>Arg1</c> = expected item, <c>Arg2</c> = action | line &lt;&lt; 8,
    /// <c>Arg3</c> = scroll item.
    /// </summary>
    EnchantItem = 23,

    /// <summary>Open a trader's window (ADR-025; trader network id packed in TileX/TileY).</summary>
    TraderOpen = 40,

    // 41 and 42 were the single-line TraderBuy / TraderSell (ADR-038).

    /// <summary>Sell a whole basket to a trader, all or nothing (ADR-025 D18; lines in <see cref="WorldCommand.Payload"/>).</summary>
    TraderSellBatch = 43,

    /// <summary>Buy a whole cart from a trader, all or nothing (ADR-025 D18; lines in <see cref="WorldCommand.Payload"/>).</summary>
    TraderBuyBatch = 44,

    /// <summary>Open or close a furnace window: TileX/TileY the furnace, Arg0 1 = open (ADR-053; FurnaceService queue).</summary>
    FurnaceOpen = 50,

    /// <summary>
    /// Move items between the bag and a furnace slot: TileX/TileY the furnace, Arg0 the slot (bit 8 = take), Arg1 the bag
    /// slot, Arg2 the quantity (low 16 bits) and the expected item id (high 16 bits) (ADR-053; FurnaceService queue).
    /// </summary>
    FurnaceTransfer = 51,

    /// <summary>Open or close a storage chest window: TileX/TileY the chest, Arg0 1 = open (ADR-072; ChestService queue).</summary>
    ChestOpen = 52,

    /// <summary>
    /// Move items between the bag and a chest slot: TileX/TileY the chest, Arg0 chest slot (low byte) + take (bit 8),
    /// Arg1 bag slot, Arg2 quantity (low 16 bits) + expected item id (high 16 bits) (ADR-072; ChestService queue).
    /// </summary>
    ChestTransfer = 53,

    /// <summary>
    /// One socket action at a forge: Arg0 the item or gem slot, Arg1 the gem bag slot, Arg2 the action (low byte) + socket
    /// (bit 8) (ADR-093, ADR-099).
    /// </summary>
    SocketItem = 90,

    /// <summary>Ask a player to trade: TileX/TileY the target's network id (ADR-059; PlayerTradeService queue).</summary>
    PlayerTradeRequest = 60,

    /// <summary>Answer a trade request: TileX/TileY the requester's network id, Arg0 1 = accept (ADR-059).</summary>
    PlayerTradeRespond = 61,

    /// <summary>Replace an offer: TileX/TileY the trade id, the lines in <see cref="WorldCommand.Payload"/> (ADR-059).</summary>
    PlayerTradeOffer = 62,

    /// <summary>Lock, unlock, confirm or cancel: TileX/TileY the trade id, Arg0 the action, Arg2 the revision (ADR-059).</summary>
    PlayerTradeCommand = 63,

    /// <summary>Allocate character points (<c>Arg0</c> = <c>PointAllocationKind</c>, <c>Arg1</c> = target id, <c>Arg2</c> = amount).</summary>
    AllocateCharacterPoint = 30,

    /// <summary>Respawn a dead player at the sanctuary (ADR-031).</summary>
    Respawn = 31,

    /// <summary>Equip or clear a skill on the 5-slot active bar (<c>Arg0</c>=slotIndex, <c>Arg1</c>=skillId) (ADR-048).</summary>
    EquipSkillSlot = 32,

    /// <summary>Creative Mode item spawn, direct slot assignment, or backpack clear (ADR-078).</summary>
    CreativeSpawnItem = 33,

    /// <summary>Toggle Creative Mode flight and no-clip locomotion (ADR-078).</summary>
    CreativeFlight = 34,

    /// <summary>Start, skip with Diamonds, or cancel timed skill training at a Skill Master NPC (ADR-080).</summary>
    SkillTraining = 35,

    /// <summary>Consume one attribute-reset consumable from the backpack and refund 100% of spent Potential (ADR-081).</summary>
    CharacterRespec = 36,

    /// <summary>Cast the held rod at the water tile in TileX/TileY (ADR-083).</summary>
    FishingCast = 70,

    /// <summary>Reel in the running cast (ADR-083).</summary>
    FishingReel = 71,

    /// <summary>Invite, accept, decline or forfeit a duel: TileX/TileY the target's network id, Arg0 the action (ADR-084; DuelService queue).</summary>
    DuelCommand = 72,

    /// <summary>Open the guild vault (ADR-085); vault commands run on the vault's own queue.</summary>
    GuildVaultOpen = 73,

    /// <summary>Deposit into the guild vault.</summary>
    GuildVaultDeposit = 74,

    /// <summary>Withdraw from the guild vault.</summary>
    GuildVaultWithdraw = 75,

    /// <summary>Donate gold to the guild.</summary>
    GuildVaultDonate = 76,

    /// <summary>Dig for the treasure (ADR-088).</summary>
    TreasureDig = 77,

    /// <summary>Give the running treasure hunt up (ADR-088).</summary>
    TreasureGiveUp = 133,

    /// <summary>Identify an auction house reader (ADR-086); auction commands run on the auction's own queue.</summary>
    AuctionOpen = 80,

    /// <summary>Put a bag stack up for sale.</summary>
    AuctionCreate = 81,

    /// <summary>Buy a listing.</summary>
    AuctionBuy = 82,

    /// <summary>Cancel an own listing.</summary>
    AuctionCancel = 83,

    /// <summary>Collect a claim.</summary>
    AuctionClaim = 84,

    /// <summary>A guild war request (ADR-097); runs on the war's own queue.</summary>
    GuildWarCommand = 85,

    /// <summary>Plant the held seed in the plot at TileX/TileY (ADR-103).</summary>
    FarmPlant = 104,

    /// <summary>Water the plot, or fill the watering can.</summary>
    FarmWater = 105,

    /// <summary>Harvest a ripe plot.</summary>
    FarmHarvest = 106,

    /// <summary>Pull up the crop of a plot.</summary>
    FarmClear = 107,


    /// <summary>A pet request (ADR-104): Arg0 the <c>PetAction</c>, Arg1 the stable slot, Arg2 the bag slot.</summary>
    PetCommand = 108,

    /// <summary>Accept the current quest of the chain (ADR-107).</summary>
    QuestAccept = 116,

    /// <summary>Turn the accepted quest in: TileX/TileY the NPC's network id, 0 from the book.</summary>
    QuestTurnIn = 117,

    /// <summary>Show (<c>Arg0</c> = 1) or hide the quest tracker line.</summary>
    QuestTrack = 118,

    /// <summary>Pass over the current quest, when it needs other players (ADR-121).</summary>
    QuestSkip = 119,

    /// <summary>Trade event tokens at the festival keeper (ADR-109).</summary>
    SeasonExchange = 121,

    /// <summary>An administrator switches the seasonal event (ADR-109 D6).</summary>
    SeasonSwitch = 122,

    /// <summary>Identify a mail reader (ADR-110); mail commands run on the mail's own queue.</summary>
    MailOpen = 123,

    /// <summary>Take what a letter sends (ADR-110 D6).</summary>
    MailSend = 124,

    /// <summary>Claim the contents of a letter (ADR-110 D6).</summary>
    MailClaim = 125,

    /// <summary>Move bag stacks into nearby chests (ADR-123).</summary>
    QuickStack = 126,

    /// <summary>Start or stop watching what the chests in reach hold (ADR-123).</summary>
    StorageWatch = 127,

    /// <summary>Pray at the shrine on <c>TileX</c>/<c>TileY</c> (ADR-126).</summary>
    ShrinePray = 128,

    /// <summary>Name the waystone on the tile the payload carries (ADR-126).</summary>
    WaystoneRename = 129,

    /// <summary>Accept a bounty contract (ADR-077) at the board on <c>TileX</c>/<c>TileY</c>: Arg0 the slot, Arg2 the day.</summary>
    BountyAccept = 130,

    /// <summary>Give a bounty contract up: Arg0 the slot, Arg2 the day.</summary>
    BountyAbandon = 131,

    /// <summary>Claim a bounty contract at the board on <c>TileX</c>/<c>TileY</c>: Arg0 the slot, Arg2 the day.</summary>
    BountyClaim = 132,

    /// <summary>Drill the next socket at a forge (ADR-197): Arg0 the slot, Arg1 the most attempts.</summary>
    DrillSocket = 134,

    /// <summary>Sleep until dawn (ADR-200 D6).</summary>
    SleepUntilDawn = 135,

    /// <summary>The next steps of a fishing contest (ADR-208): Arg0 the first step, Arg1 the count, the tile the bits.</summary>
    FishingPlay = 136,
}

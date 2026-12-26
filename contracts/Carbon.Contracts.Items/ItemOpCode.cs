// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Contracts.Items;

/// <summary>
/// Carbon inventory, hotbar, and crafting protocol opcodes.
/// <para>Range <c>0x4000–0x40FF</c> is reserved for the Items module.</para>
/// </summary>
public static class ItemOpCode
{
    // ── C2S: Client → Server (0x4001–0x400F) ────────────────────────────────

    /// <summary>Client requests a full inventory slot sync.</summary>
    public const ushort InventoryRequest = 0x4001;

    /// <summary>Client selects an active hotbar tool/weapon slot.</summary>
    public const ushort SelectHotbarSlot = 0x4002;

    /// <summary>Client requests crafting a recipe.</summary>
    public const ushort CraftItem = 0x4003;

    /// <summary>Client requests swapping/moving/equipping an inventory or armor slot.</summary>
    public const ushort MoveInventorySlot = 0x4004;

    /// <summary>Client requests enhancing a tool, weapon, or armor piece in the Forge.</summary>
    public const ushort UpgradeInventoryItem = 0x4005;

    /// <summary>Client requests dropping an item stack onto the ground.</summary>
    public const ushort DropInventoryItem = 0x4006;

    // 0x4007 / 0x4008 were VendorBuyItem / VendorSellItem (any friendly NPC, unlimited stock), no caller since village
    // traders (ADR-025), retired by ADR-038: never reuse them.

    // 0x4009 was RepairInventoryItem (gold-only full repair), retired by ADR-028: never reuse it. See RepairItemRequest.

    /// <summary>Client requests splitting part of a bag stack into another bag slot (ADR-020).</summary>
    public const ushort SplitInventorySlot = 0x400A;

    /// <summary>Client requests a server-side merge and sort of the backpack (ADR-020).</summary>
    public const ushort SortInventory = 0x400B;

    /// <summary>Client requests destroying items in a slot permanently (ADR-020).</summary>
    public const ushort DestroyInventoryItem = 0x400C;

    /// <summary>Client requests spawning, setting, or clearing inventory items in Creative Mode (ADR-078).</summary>
    public const ushort CreativeSpawnItem = 0x400D;

    // ── S2C: Server → Client stream (0x4020–0x402F) ─────────────────────────

    /// <summary>Streamed inventory slot entry answering <see cref="InventoryRequest"/>.</summary>
    public const ushort InventorySlotItem = 0x4020;

    // ── Trading with village traders (0x4040–0x404F, ADR-025) ──────────────

    /// <summary>C2S: open a trader's window (answered with <see cref="TraderStock"/>).</summary>
    public const ushort TraderOpen = 0x4040;

    // 0x4041 / 0x4042 were TraderBuy / TraderSell (one line, no basket total), superseded by TraderBuyBatch /
    // TraderSellBatch (ADR-025 D18) and retired by ADR-038: never reuse them.

    /// <summary>S2C: a trader's stock, prices, restock countdown and the player's sell prices.</summary>
    public const ushort TraderStock = 0x4048;

    // ── Repair with materials (0x4050–0x4057, ADR-028) ─────────────────────

    /// <summary>C2S: repair one item for materials (and a blacksmith fee), answered with <see cref="RepairItemResult"/>.</summary>
    public const ushort RepairItemRequest = 0x4050;

    /// <summary>S2C: the outcome of <see cref="RepairItemRequest"/>.</summary>
    public const ushort RepairItemResult = 0x4051;

    // ── Trader basket and cart (0x4052–0x4057, ADR-025 D18) ────────────────

    /// <summary>C2S: sell a whole basket of bag lines to a trader, all or nothing (answered with <see cref="TraderBatchResult"/>).</summary>
    public const ushort TraderSellBatch = 0x4052;

    /// <summary>C2S: buy a whole cart of stock lines from a trader, all or nothing (answered with <see cref="TraderBatchResult"/>).</summary>
    public const ushort TraderBuyBatch = 0x4053;

    /// <summary>S2C: the outcome of <see cref="TraderSellBatch"/> or <see cref="TraderBuyBatch"/>.</summary>
    public const ushort TraderBatchResult = 0x4054;

    // ── Auction house (0x4060–0x406F, ADR-086) ─────────────────────────────
    /// <summary>C2S: a page of listings.</summary>
    public const ushort AuctionQuery = 0x4060;

    /// <summary>C2S: put a bag stack up for sale.</summary>
    public const ushort AuctionCreate = 0x4061;

    /// <summary>C2S: buy, cancel or claim.</summary>
    public const ushort AuctionCommand = 0x4062;

    /// <summary>S2C: a page of listings.</summary>
    public const ushort AuctionPage = 0x4068;

    /// <summary>S2C: own listings and claim box.</summary>
    public const ushort AuctionOwnStatus = 0x4069;

    /// <summary>S2C: the outcome of an auction request.</summary>
    public const ushort AuctionResult = 0x406A;

    // 0x4058 was StatusEffectSync, moved to EntityOpCode (0x1239) by ADR-070 and retired: never reuse it.

    // 0x4078 / 0x4079 were PlayerDeath / RespawnRequest, moved to EntityOpCode (0x123A / 0x1207) by ADR-070 and retired: never reuse them.

    // ── S2C: Server → Client push (0x4030–0x40FF) ───────────────────────────

    /// <summary>Unilateral notification that a player inventory slot changed.</summary>
    public const ushort InventorySlotChanged = 0x4030;

    /// <summary>Reply to <see cref="UpgradeInventoryItem"/>: the rolled enhancement outcome (ADR-024).</summary>
    public const ushort EnhancementResult = 0x4031;

    /// <summary>World-wide notice of a notable enhancement (a high-level success or a destroyed item).</summary>
    public const ushort EnhancementAnnouncement = 0x4032;

    // 0x4080 was PlayerOxygenSync, moved to EntityOpCode (0x123B) by ADR-070 and retired: never reuse it.

    // ── Party rifts (ADR-106) ──────────────────────────────────────────────

    /// <summary>C2S: ask about, open, answer or leave a rift; answered with <see cref="RiftStatus"/>.</summary>
    public const ushort RiftCommand = 0x4084;

    /// <summary>S2C: the state of the player's rift offer or run.</summary>
    public const ushort RiftStatus = 0x4085;

    // 0x4088 was StaminaStatusSync, moved to EntityOpCode (0x123C) by ADR-070 and retired: never reuse it.

    // ── Durability (0x4090–0x4097, ADR-035) ─────────────────────────────────

    /// <summary>S2C: the owner's item is about to break, or broke and was destroyed (ADR-035).</summary>
    public const ushort ItemDurabilityAlert = 0x4090;

    // ── Mail (ADR-110) ──────────────────────────────────────────────────────

    /// <summary>C2S: the unread count or a page of the inbox; answered with <see cref="MailPage"/> or <see cref="MailNotice"/>.</summary>
    public const ushort MailQuery = 0x4094;

    /// <summary>C2S: send a letter; answered with <see cref="MailNotice"/>.</summary>
    public const ushort MailSend = 0x4095;

    /// <summary>C2S: claim, delete or mark a letter read; answered with <see cref="MailNotice"/>.</summary>
    public const ushort MailCommand = 0x4096;

    /// <summary>S2C: a page of the inbox.</summary>
    public const ushort MailPage = 0x4098;

    /// <summary>S2C: the outcome of a mail request, or the arrival of a letter.</summary>
    public const ushort MailNotice = 0x4099;

    // 0x40A0..0x40A3 were RememberTokenRequest, RememberTokenResult, TokenSignInRequest, RememberTokenRevoke,
    // moved to IdentityOpCode (0x0107..0x0109, 0x0112) by ADR-070 and retired: never reuse them.

    // ── Sockets (ADR-093, ADR-099) ──────────────────────────────────────────
    /// <summary>C2S: insert or remove a gem, cut a rough gem or combine gems at a forge, answered with a <c>MutationResult</c>.</summary>
    public const ushort SocketItemRequest = 0x40A4;

    // ── Base defence (0x40A8–0x40AF, ADR-096) ──────────────────────────

    /// <summary>S2C: the state of a base defence battle, or why it did not start (ADR-096).</summary>
    public const ushort DefenceStatus = 0x40A8;

    // ── Enchanting (0x40B8–0x40BF, ADR-052) ────────────────────────────────
    /// <summary>C2S: enchant, cleanse or reroll one item with a scroll at a forge, answered with <see cref="EnchantItemResult"/>.</summary>
    public const ushort EnchantItemRequest = 0x40B8;

    /// <summary>S2C: the outcome of <see cref="EnchantItemRequest"/>.</summary>
    public const ushort EnchantItemResult = 0x40B9;

    // ── Player-to-player trade (0x40C0–0x40CF, ADR-059) ─────────────────

    /// <summary>C2S: ask a nearby player to trade (answered with <see cref="PlayerTradeStatus"/>).</summary>
    public const ushort PlayerTradeRequest = 0x40C0;

    /// <summary>C2S: accept or decline a trade request (<see cref="PlayerTradeInvite"/>).</summary>
    public const ushort PlayerTradeRespond = 0x40C1;

    /// <summary>C2S: replace the own offer in an open trade.</summary>
    public const ushort PlayerTradeOffer = 0x40C2;

    /// <summary>C2S: lock, unlock, confirm or cancel a trade.</summary>
    public const ushort PlayerTradeCommand = 0x40C3;

    /// <summary>S2C: a nearby player asks to trade.</summary>
    public const ushort PlayerTradeInvite = 0x40C8;

    /// <summary>S2C: the whole state of a trade, sent to both players on every change.</summary>
    public const ushort PlayerTradeStatus = 0x40C9;

    // ── Furnace smelting (0x40B0–0x40B7, ADR-053) ──────────────────────────

    /// <summary>C2S: open (watch) or close a furnace window; answered with <see cref="FurnaceStatus"/> or a <c>MutationResult</c> failure.</summary>
    public const ushort FurnaceOpen = 0x40B0;

    /// <summary>C2S: put a bag stack into a furnace slot or take a furnace slot into the bag; answered with <see cref="FurnaceStatus"/>.</summary>
    public const ushort FurnaceTransfer = 0x40B1;

    /// <summary>S2C: a furnace's slots, fuel and smelt progress, sent to the players watching it whenever it changes.</summary>
    public const ushort FurnaceStatus = 0x40B4;

    // ── Storage chests (0x40D0–0x40D7, ADR-072) ──────────────────────────

    /// <summary>C2S: open (watch) or close a chest window; answered with <see cref="ChestStatus"/> or a <c>MutationResult</c> failure.</summary>
    public const ushort ChestOpen = 0x40D0;

    /// <summary>C2S: move an item stack between the bag and a chest slot; answered with <see cref="ChestStatus"/>.</summary>
    public const ushort ChestTransfer = 0x40D1;

    /// <summary>S2C: a chest's occupied slots and capacity, sent to the players watching it whenever it changes.</summary>
    public const ushort ChestStatus = 0x40D4;

    // ── Craft from nearby chests and quick stack (ADR-123) ─────────────────

    /// <summary>C2S: move bag stacks into nearby chests that hold the item; answered with <see cref="QuickStackResult"/>.</summary>
    public const ushort QuickStack = 0x40D2;

    /// <summary>C2S: start or stop watching what the chests in reach hold; answered with <see cref="NearbyStorage"/> pushes.</summary>
    public const ushort StorageWatch = 0x40D3;

    /// <summary>S2C: item totals of the chests in reach.</summary>
    public const ushort NearbyStorage = 0x40D5;

    /// <summary>S2C: how many items <see cref="QuickStack"/> moved.</summary>
    public const ushort QuickStackResult = 0x40D6;

    // ── Challenge tower (0x40D8–0x40DF, ADR-095) ─────────────────────────

    /// <summary>C2S: query, enter, leave or claim from the challenge tower; answered with <see cref="TowerStatus"/>.</summary>
    public const ushort TowerCommand = 0x40D8;

    /// <summary>S2C: tower progress and the state of the own run.</summary>
    public const ushort TowerStatus = 0x40DC;

    // ── Bounty board (0x40E0–0x40E7, ADR-077) ──────────────────────────────

    /// <summary>C2S: query, accept, claim, or abandon a daily bounty contract; answered with <see cref="BountyStatus"/>.</summary>
    public const ushort BountyAction = 0x40E0;

    /// <summary>S2C: the player's daily bounty board contracts and progress.</summary>
    public const ushort BountyStatus = 0x40E4;

    // ── Codex (0x40EC–0x40ED, ADR-079) ─────────────────────────────────────

    /// <summary>S2C: full character codex and unlocked Tier-3 drops snapshot.</summary>
    public const ushort CodexStatus = 0x40EC;

    /// <summary>S2C: live progress delta (kill, biome, or item discovery) and Tier-3 drops when unlocked.</summary>
    public const ushort CodexProgress = 0x40ED;

    // ── Lucky Wheel (0x40F0–0x40F7, ADR-082) ────────────────────────────────

    /// <summary>C2S: spin the Fortune Teller's Lucky Wheel once or 10 times; answered with <see cref="LuckyWheelSpinResult"/>.</summary>
    public const ushort LuckyWheelSpinRequest = 0x40F0;

    /// <summary>S2C: outcome and server-rolled wedge indices for <see cref="LuckyWheelSpinRequest"/>.</summary>
    public const ushort LuckyWheelSpinResult = 0x40F1;

    // ── Fishing (0x40F8–0x40FF, ADR-083) ────────────────────────────────

    /// <summary>C2S: cast the held rod at a water tile; answered with <c>MutationResult</c>, then <see cref="FishingStatus"/> pushes.</summary>
    public const ushort FishingCast = 0x40F8;

    /// <summary>C2S: reel in the running cast; answered with <c>MutationResult</c>, then a <see cref="FishingStatus"/> push.</summary>
    public const ushort FishingReel = 0x40F9;

    /// <summary>S2C: the state of the player's own cast.</summary>
    public const ushort FishingStatus = 0x40FC;

    /// <summary>S2C: what others see of a player's cast (ADR-153).</summary>
    public const ushort AnglerSeen = 0x40FD;

    // ── Treasure maps (0x4070–0x4077, ADR-088) ──────────────────────────

    /// <summary>C2S: dig where the player stands, or give the hunt up; answered with <c>MutationResult</c>, then <see cref="TreasureStatus"/> pushes.</summary>
    public const ushort TreasureDig = 0x4070;

    /// <summary>S2C: the state of the player's own treasure hunt.</summary>
    public const ushort TreasureStatus = 0x4074;

    // ── Seasonal events (0x4076, ADR-109) ───────────────────────────────

    /// <summary>Client trades event tokens at the festival keeper.</summary>
    public const ushort SeasonExchange = 0x4076;

    // ── Quest chain (0x408C–0x408D, ADR-107) ────────────────────────────

    /// <summary>C2S: accept, turn in or track the current quest; answered with <c>MutationResult</c>.</summary>
    public const ushort QuestCommand = 0x408C;

    /// <summary>S2C: the state of the player's own quest chain.</summary>
    public const ushort QuestStatus = 0x408D;
}

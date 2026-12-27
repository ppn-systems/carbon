// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Contracts.Items;

/// <summary>
/// Opcodes of the item module, band <c>0x5000-0x5FFF</c> (ADR-191 D2): a request is even, the packet that answers only it is the
/// request + 1, and everything else the server sends starts at the band + <c>0x800</c>.
/// </summary>
public static class ItemOpCode
{
    // ── Inventory ───────────────────────────────────────────────────────────────
    // The bag and the hotbar.

    /// <summary>Client requests a full inventory slot sync.</summary>
    public const ushort ListInventory = 0x5000;

    /// <summary>Streamed inventory slot entry answering <see cref="ListInventory"/>.</summary>
    public const ushort ListInventoryReply = 0x5001;

    /// <summary>Client selects an active hotbar tool/weapon slot.</summary>
    public const ushort SelectHotbarSlot = 0x5002;

    /// <summary>Client requests swapping/moving/equipping an inventory or armor slot.</summary>
    public const ushort MoveInventorySlot = 0x5004;

    /// <summary>Client requests dropping an item stack onto the ground.</summary>
    public const ushort DropInventoryItem = 0x5006;

    /// <summary>Client requests splitting part of a bag stack into another bag slot (ADR-020).</summary>
    public const ushort SplitInventorySlot = 0x5008;

    /// <summary>Client requests a server-side merge and sort of the backpack (ADR-020).</summary>
    public const ushort SortInventory = 0x500A;

    /// <summary>Client requests destroying items in a slot permanently (ADR-020).</summary>
    public const ushort DestroyInventoryItem = 0x500C;

    /// <summary>Unilateral notification that a player inventory slot changed.</summary>
    public const ushort InventorySlotChangedEvent = 0x5800;

    /// <summary>S2C: the owner's item is about to break, or broke and was destroyed (ADR-035).</summary>
    public const ushort ItemDurabilityAlertEvent = 0x5801;

    // ── Creative ────────────────────────────────────────────────────────────────
    // Items taken from the catalog of creative mode.

    /// <summary>Client requests spawning, setting, or clearing inventory items in Creative Mode (ADR-078).</summary>
    public const ushort CreativeSpawnItem = 0x5020;

    // ── Crafting ────────────────────────────────────────────────────────────────
    // Making an item from materials.

    /// <summary>Client requests crafting a recipe.</summary>
    public const ushort CraftItem = 0x5040;

    // ── Smelting ────────────────────────────────────────────────────────────────
    // Furnaces.

    /// <summary>C2S: open (watch) or close a furnace window; answered with <see cref="FurnaceChangedEvent"/> or a <c>MutationResultEvent</c> failure.</summary>
    public const ushort OpenFurnace = 0x5060;

    /// <summary>C2S: put a bag stack into a furnace slot or take a furnace slot into the bag; answered with <see cref="FurnaceChangedEvent"/>.</summary>
    public const ushort TransferFurnaceItem = 0x5062;

    /// <summary>S2C: a furnace's slots, fuel and smelt progress, sent to the players watching it whenever it changes.</summary>
    public const ushort FurnaceChangedEvent = 0x5860;

    // ── Storage ─────────────────────────────────────────────────────────────────
    // Chests and what is stored near.

    /// <summary>C2S: open (watch) or close a chest window; answered with <see cref="ChestChangedEvent"/> or a <c>MutationResultEvent</c> failure.</summary>
    public const ushort OpenChest = 0x5080;

    /// <summary>C2S: move an item stack between the bag and a chest slot; answered with <see cref="ChestChangedEvent"/>.</summary>
    public const ushort TransferChestItem = 0x5082;

    /// <summary>C2S: move bag stacks into nearby chests that hold the item; answered with <see cref="QuickStackItemsReply"/>.</summary>
    public const ushort QuickStackItems = 0x5084;

    /// <summary>S2C: how many items <see cref="QuickStackItems"/> moved.</summary>
    public const ushort QuickStackItemsReply = 0x5085;

    /// <summary>C2S: start or stop watching what the chests in reach hold; answered with <see cref="NearbyStorageChangedEvent"/> pushes.</summary>
    public const ushort WatchStorage = 0x5086;

    /// <summary>S2C: a chest's occupied slots and capacity, sent to the players watching it whenever it changes.</summary>
    public const ushort ChestChangedEvent = 0x5880;

    /// <summary>S2C: item totals of the chests in reach.</summary>
    public const ushort NearbyStorageChangedEvent = 0x5881;

    // ── Forge ───────────────────────────────────────────────────────────────────
    // Enhancing, enchanting, sockets and repair.

    /// <summary>Client requests enhancing a tool, weapon, or armor piece in the Forge.</summary>
    public const ushort UpgradeInventoryItem = 0x50A0;

    /// <summary>Reply to <see cref="UpgradeInventoryItem"/>: the rolled enhancement outcome (ADR-024).</summary>
    public const ushort UpgradeInventoryItemReply = 0x50A1;

    /// <summary>C2S: repair one item for materials (and a blacksmith fee), answered with <see cref="RepairItemReply"/>.</summary>
    public const ushort RepairItem = 0x50A2;

    /// <summary>S2C: the outcome of <see cref="RepairItem"/>.</summary>
    public const ushort RepairItemReply = 0x50A3;

    /// <summary>C2S: insert or remove a gem, cut a rough gem or combine gems at a forge, answered with a <c>MutationResultEvent</c>.</summary>
    public const ushort SocketItemRequest = 0x50A4;

    /// <summary>C2S: enchant, cleanse or reroll one item with a scroll at a forge, answered with <see cref="EnchantItemReply"/>.</summary>
    public const ushort EnchantItemRequest = 0x50A6;

    /// <summary>S2C: the outcome of <see cref="EnchantItemRequest"/>.</summary>
    public const ushort EnchantItemReply = 0x50A7;

    /// <summary>World-wide notice of a notable enhancement (a high-level success or a destroyed item).</summary>
    public const ushort EnhancementAnnouncedEvent = 0x58A0;

    // ── Traders ─────────────────────────────────────────────────────────────────
    // Buying from and selling to village traders.

    /// <summary>C2S: open a trader's window (answered with <see cref="TraderStockChangedEvent"/>).</summary>
    public const ushort OpenTrader = 0x50C0;

    /// <summary>C2S: sell a whole basket of bag lines to a trader, all or nothing (answered with <see cref="TradeBatchResultEvent"/>).</summary>
    public const ushort SellItemsToTrader = 0x50C2;

    /// <summary>C2S: buy a whole cart of stock lines from a trader, all or nothing (answered with <see cref="TradeBatchResultEvent"/>).</summary>
    public const ushort BuyItemsFromTrader = 0x50C4;

    /// <summary>S2C: a trader's stock, prices, restock countdown and the player's sell prices.</summary>
    public const ushort TraderStockChangedEvent = 0x58C0;

    /// <summary>S2C: the outcome of <see cref="SellItemsToTrader"/> or <see cref="BuyItemsFromTrader"/>.</summary>
    public const ushort TradeBatchResultEvent = 0x58C1;

    // ── Exchange ────────────────────────────────────────────────────────────────
    // Trade between two players.

    /// <summary>C2S: ask a nearby player to trade (answered with <see cref="PlayerTradeChangedEvent"/>).</summary>
    public const ushort RequestPlayerTrade = 0x50E0;

    /// <summary>C2S: accept or decline a trade request (<see cref="PlayerTradeInvitedEvent"/>).</summary>
    public const ushort AnswerPlayerTrade = 0x50E2;

    /// <summary>C2S: replace the own offer in an open trade.</summary>
    public const ushort SetPlayerTradeOffer = 0x50E4;

    /// <summary>C2S: lock, unlock, confirm or cancel a trade.</summary>
    public const ushort PlayerTradeCommand = 0x50E6;

    /// <summary>S2C: a nearby player asks to trade.</summary>
    public const ushort PlayerTradeInvitedEvent = 0x58E0;

    /// <summary>S2C: the whole state of a trade, sent to both players on every change.</summary>
    public const ushort PlayerTradeChangedEvent = 0x58E1;

    // ── Auctions ────────────────────────────────────────────────────────────────
    // The auction house.

    /// <summary>C2S: a page of listings.</summary>
    public const ushort ListAuctions = 0x5100;

    /// <summary>S2C: a page of listings.</summary>
    public const ushort ListAuctionsReply = 0x5101;

    /// <summary>C2S: put a bag stack up for sale.</summary>
    public const ushort CreateAuction = 0x5102;

    /// <summary>C2S: buy, cancel or claim.</summary>
    public const ushort AuctionCommand = 0x5104;

    /// <summary>S2C: own listings and claim box.</summary>
    public const ushort OwnAuctionsChangedEvent = 0x5900;

    /// <summary>S2C: the outcome of an auction request.</summary>
    public const ushort AuctionResultEvent = 0x5901;

    // ── Mail ────────────────────────────────────────────────────────────────────
    // Letters and what they carry.

    /// <summary>C2S: the unread count or a page of the inbox; answered with <see cref="ListMailReply"/> or <see cref="MailNoticeEvent"/>.</summary>
    public const ushort ListMail = 0x5120;

    /// <summary>S2C: a page of the inbox.</summary>
    public const ushort ListMailReply = 0x5121;

    /// <summary>C2S: send a letter; answered with <see cref="MailNoticeEvent"/>.</summary>
    public const ushort SendMail = 0x5122;

    /// <summary>C2S: claim, delete or mark a letter read; answered with <see cref="MailNoticeEvent"/>.</summary>
    public const ushort MailCommand = 0x5124;

    /// <summary>S2C: the outcome of a mail request, or the arrival of a letter.</summary>
    public const ushort MailNoticeEvent = 0x5920;
}

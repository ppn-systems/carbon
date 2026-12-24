// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.World.Quests;
using System;
using System.Numerics;
using Carbon.Contracts.Items;
using Carbon.Contracts.Common;
using Carbon.Contracts.Entities;
using Carbon.Desktop.Abstractions.Auction;
using Carbon.Desktop.Abstractions.Chat;
using Carbon.Desktop.Abstractions.Mail;
using Carbon.Desktop.Abstractions.Social;
using Carbon.Desktop.Abstractions.World.Bounties;
using Carbon.Desktop.Abstractions.World.Duels;
using Carbon.Desktop.Abstractions.World.GuildWars;
using Carbon.Desktop.Abstractions.World.Parties;
using Carbon.Desktop.Abstractions.World.Interaction;
using Carbon.Desktop.Abstractions.World.PlayerTrade;
using Carbon.Desktop.Abstractions.World.Repair;
using Carbon.Desktop.Abstractions.World.Smelting;
using Carbon.Desktop.Abstractions.World.Storage;
using Carbon.Desktop.Abstractions.World.Trading;
using Carbon.Maps.Building.Structures;

namespace Carbon.Desktop.Abstractions.World;

/// <summary>
/// Role-segregated gameplay command dispatch port for movement, combat, harvesting, crafting, and construction (ISP).
/// </summary>
public interface IGameplayController : IQuestActions
{
    /// <summary>Advances client simulation, prediction reconciliation, chunk streaming, and interpolation for the frame.</summary>
    void Update(double dt, Vector2 moveDir, bool sprint, bool jump = false);

    /// <summary>Selects a hotbar slot (<c>0..8</c>) and updates active tool/weapon harvest tier.</summary>
    void SelectHotbarSlot(byte slotIndex);

    /// <summary>Executes primary attack, structure placement, tool harvest, or consumable action aimed toward <paramref name="aimWorldPosition"/>.</summary>
    bool TryTriggerPrimaryAction(Vector2 aimWorldPosition, out (int ChunkX, int ChunkY) invalidatedChunk);

    /// <summary>Attempts to craft <paramref name="quantity"/> instances of <paramref name="recipeId"/>.</summary>
    bool TryCraftRecipe(ushort recipeId, ushort quantity = 1);

    /// <summary>Gets repairing one item at a station or blacksmith (ADR-028).</summary>
    IRepairSession Repair { get; }

    /// <summary>Gets furnace smelting (ADR-053).</summary>
    IFurnaceSession Smelting { get; }

    /// <summary>Gets the auction house (ADR-086).</summary>
    IAuctionSession Auction { get; }

    /// <summary>Gets mail (ADR-110).</summary>
    IMailSession Mail { get; }

    /// <summary>Gets storage chests (ADR-072).</summary>
    IChestSession Storage { get; }

    /// <summary>Asks to dig where the player stands during a treasure hunt (ADR-088).</summary>
    bool TryDigTreasure() => false;

    /// <summary>Asks to give the running treasure hunt up.</summary>
    bool TryGiveUpTreasure() => false;

    /// <summary>Gets daily bounty board commands (ADR-077).</summary>
    IBountySession Bounties { get; }

    /// <summary>Gets player-to-player trade (ADR-059).</summary>
    IPlayerTradeSession PlayerTrade { get; }

    /// <summary>Gets consensual duels (ADR-084).</summary>
    IDuelSession Duels { get; }

    /// <summary>Gets the scheduled guild wars (ADR-097).</summary>
    IGuildWarSession GuildWars { get; }

    /// <summary>Asks to summon, dismiss, feed or release a pet (ADR-104); false when nothing was sent.</summary>
    bool TrySendPetCommand(PetAction action, byte slot, byte bagSlot) => false;

    /// <summary>Gets the party session (ADR-101).</summary>
    IPartySession Parties { get; }

    /// <summary>Gets chat (ADR-058).</summary>
    IChatSession Chat { get; }

    /// <summary>Gets friends and guilds (ADR-060).</summary>
    ISocialSession Social { get; }

    /// <summary>Gets trading with village traders (ADR-025).</summary>
    ITraderSession Trading { get; }

    /// <summary>Attempts to harvest or damage the nearest natural prop beside the local player.</summary>
    bool TryHarvestNearbyProp(out (int ChunkX, int ChunkY) modifiedChunk);

    /// <summary>Asks the server to place a blueprint of <paramref name="structureType"/> at the target world tile when holding a matching kit.</summary>
    bool TryPlaceStructure(int tileX, int tileY, StructureKind structureType, StructureRotation rotation = StructureRotation.North);

    /// <summary>Asks the server to place a dragged batch of blueprints (up to 32 tiles) of one type and rotation.</summary>
    bool TryPlaceStructureBatch(ReadOnlySpan<(int X, int Y)> tiles, StructureKind structureType, StructureRotation rotation = StructureRotation.North) => false;

    /// <summary>
    /// Asks the server to open or close the door at a world tile. The caller picks the door
    /// (<see cref="InteractionTargeting.SelectNearest"/>); the server checks the range.
    /// </summary>
    bool TryToggleDoor(int tileX, int tileY);

    /// <summary>Attempts to demolish a placed structure at <paramref name="aimWorldPosition"/>.</summary>
    bool TryDemolishStructure(Vector2 aimWorldPosition, out (int ChunkX, int ChunkY) modifiedChunk)
    {
        modifiedChunk = default;
        return false;
    }

    /// <summary>Requests starting or continuing repairs on the owned structure at the tile.</summary>
    bool TryRepairStructure(int tileX, int tileY) => false;

    /// <summary>Requests uninstalling a minifiable structure at the tile, returning its materials and kit.</summary>
    bool TryUninstallStructure(int tileX, int tileY) => false;

    /// <summary>Requests marking or clearing a no-roof zone at the tile.</summary>
    bool TryToggleNoRoof(int tileX, int tileY, bool noRoof) => false;

    /// <summary>Requests granting or revoking shared build/door access for another character.</summary>
    bool TryUpdateBuildPermission(string targetCharacterName, bool allow) => false;

    /// <summary>Casts active skill <paramref name="skillId"/> toward <paramref name="aimWorldPosition"/>.</summary>
    bool TryCastSkill(ushort skillId, Vector2 aimWorldPosition);

    /// <summary>Requests moving, swapping, merging, or equipping between inventory slots (<c>0..41</c>).</summary>
    bool TryMoveInventorySlot(ushort fromSlot, ushort toSlot);

    /// <summary>Right-click quick-equips armor or shuttles an item between backpack and hotbar.</summary>
    bool TryQuickMoveInventorySlot(ushort slotIndex);

    /// <summary>
    /// Requests forge enhancement (<c>+1..+10</c>) on the item in <paramref name="slotIndex"/>, spending the protection
    /// scroll <paramref name="protectionItemId"/> when non-zero. The server rolls the outcome (ADR-024).
    /// </summary>
    bool TryUpgradeInventoryItem(ushort slotIndex, ushort protectionItemId = 0);

    /// <summary>
    /// Requests one Enchanting panel action at a forge (ADR-052): <paramref name="action"/> on the item in
    /// <paramref name="slotIndex"/> with the scroll <paramref name="scrollItemId"/> (and line <paramref name="lineIndex"/>
    /// for a cleanse or reroll). The server rolls the line and its rank.
    /// </summary>
    bool TryEnchantItem(ushort slotIndex, EnchantAction action, ushort scrollItemId, byte lineIndex) => false;

    /// <summary>
    /// Requests one socket action at a forge (ADR-093, ADR-099): insert the gem of <paramref name="gemSlotIndex"/> into
    /// socket <paramref name="socketIndex"/> of the item in <paramref name="slotIndex"/>, remove it, or cut or combine the
    /// gem in <paramref name="slotIndex"/>.
    /// </summary>
    bool TrySocketItem(SocketAction action, ushort slotIndex, byte socketIndex, ushort gemSlotIndex) => false;

    /// <summary>Drops <paramref name="quantity"/> units from <paramref name="slotIndex"/> onto the ground.</summary>
    bool TryDropInventoryItem(ushort slotIndex, int quantity);

    /// <summary>
    /// Requests moving <paramref name="quantity"/> units of the bag stack in <paramref name="fromSlot"/> into the first
    /// empty bag slot (ADR-020).
    /// </summary>
    bool TrySplitInventorySlot(ushort fromSlot, int quantity);

    /// <summary>Requests a server-side merge and sort of the backpack (ADR-020).</summary>
    bool TrySortInventory();

    /// <summary>Requests destroying <paramref name="quantity"/> units (<c>&lt;= 0</c> = all) of <paramref name="slotIndex"/> permanently (ADR-020).</summary>
    bool TryDestroyInventoryItem(ushort slotIndex, int quantity);

    /// <summary>Requests spawning, assigning, or clearing inventory slots in Creative Mode (ADR-078).</summary>
    bool TryCreativeSpawnItem(ushort itemId, ushort quantity, ushort targetSlot, Carbon.Contracts.Items.CreativeInventoryOp operation) => false;

    /// <summary>Requests toggling Creative Mode flight and terrain/entity no-clip (ADR-078).</summary>
    bool TrySetCreativeFlight(bool isFlying) => false;

    /// <summary>
    /// Asks the server to pick up a ground loot drop. The caller picks the drop
    /// (<see cref="InteractionTargeting.SelectNearest"/>); the server checks the range and the loot lock.
    /// </summary>
    bool TryPickupLoot(ulong lootNetworkId);

    /// <summary>Sets or clears the locked target network ID (<c>0</c> clears lock).</summary>
    void SetLockedTarget(ulong networkId);

    /// <summary>Selects or cycles the nearest alive hostile monster within <paramref name="maxRange"/> world units.</summary>
    bool CycleNearestHostileTarget(float maxRange = 340f);

    /// <summary>Allocates potential points to an attribute (ADR-080).</summary>
    bool TryAllocateCharacterPoint(PointAllocationKind kind, ushort targetId, ushort amount = 1);

    /// <summary>Consumes one attribute-reset elixir from the backpack and refunds 100% of spent Potential (ADR-081).</summary>
    bool TryRespecAttributes() => false;

    /// <summary>Starts, skips with Diamonds, or cancels timed skill training at a Skill Master NPC (ADR-080).</summary>
    bool TrySkillTraining(ulong npcNetworkId, ushort skillId, SkillTrainingOp operation) => false;

    /// <summary>Requests spinning the Fortune Teller's Lucky Wheel (<c>1x</c> or <c>10x</c>; ADR-082).</summary>
    bool TrySpinLuckyWheel(ulong npcNetworkId, byte spinCount) => false;

    /// <summary>Sends a challenge tower command (ADR-095).</summary>
    /// <param name="action">What to do.</param>
    /// <param name="npcNetworkId">The nearby Tower Keeper; 0 to leave a run.</param>
    /// <param name="floor">Floor to start on, or milestone floor to claim.</param>
    /// <returns><see langword="false"/> when it could not be sent.</returns>
    bool TrySendTowerCommand(TowerAction action, ulong npcNetworkId, byte floor) => false;

    /// <summary>Asks the festival keeper for <paramref name="quantity"/> of an offer (ADR-109).</summary>
    /// <returns><see langword="false"/> when it could not be sent.</returns>
    bool TrySeasonExchange(ulong keeperNetworkId, ushort itemId, ushort quantity = 1) => false;

    /// <summary>Sends a party rift command (ADR-106).</summary>
    /// <param name="action">What to do.</param>
    /// <param name="npcNetworkId">The nearby Rift Keeper, for a query or a new offer; otherwise 0.</param>
    /// <param name="tier">The tier to open.</param>
    /// <returns>Whether the command was sent.</returns>
    bool TrySendRiftCommand(RiftAction action, ulong npcNetworkId, byte tier) => false;

    /// <summary>Lists the destinations of the waystone on the tile, or renames it (ADR-126).</summary>
    /// <returns>Whether the command was sent.</returns>
    bool TrySendWaystoneCommand(Carbon.Contracts.Maps.WaystoneCommandKind kind, int tileX, int tileY, string name) => false;

    /// <summary>Starts a prayer at the shrine on the tile (ADR-126).</summary>
    /// <returns>Whether the request was sent.</returns>
    bool TryPrayAtShrine(int tileX, int tileY) => false;

    /// <summary>Assigns or clears an active skill bar slot (<c>0..4</c>) (ADR-048).</summary>
    bool TryEquipSkillSlot(byte slotIndex, ushort skillId) => false;

    /// <summary>
    /// Asks the server to rest (sleep in a nearby bed, otherwise sit) or, when already resting, to stand up (ADR-018).
    /// </summary>
    /// <returns><see langword="true"/> when the request was sent.</returns>
    bool TryToggleRest();

    /// <summary>
    /// Asks the server to respawn the dead local player (ADR-031) either at the sanctuary or in place for diamonds.
    /// </summary>
    /// <returns><see langword="true"/> when a request was sent; <see langword="false"/> when alive or already waiting.</returns>
    bool TryRequestRespawn(RespawnMode mode = RespawnMode.Sanctuary) => false;

    /// <summary>
    /// Requests boarding a world portal or Skyhaven airship balloon dock (ADR-050).
    /// </summary>
    System.Threading.Tasks.Task RequestPortalInteractAsync(string targetWorldId, int portalTileX, int portalTileY) =>
        System.Threading.Tasks.Task.CompletedTask;

    /// <summary>Asks the server to plant, water, harvest or clear a farm plot (ADR-103).</summary>
    bool TryFarm(Carbon.Contracts.Maps.FarmActionKind action, int tileX, int tileY) => false;
}

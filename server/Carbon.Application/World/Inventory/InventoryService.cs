// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Numerics;
using System;
using Carbon.Application.World.Loot;
using Carbon.Application.World.Players;
using Carbon.Application.World.Replication.Messages;
using Carbon.Application.World.Replication;
using Carbon.Application.World.Storage;
using Carbon.Contracts.Common;
using Carbon.Economy.Config;
using Carbon.Economy.Enchanting;
using Carbon.Economy.Gems;
using Carbon.Economy.Enhancement;
using Carbon.Economy.Repair;
using Carbon.Economy;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Crafting;
using Carbon.Items.Definitions;
using Carbon.Items.Repair;
using Carbon.Maps.Building;
using Carbon.Primitives.Random;
using Carbon.Simulation.World;
using Carbon.Items.Enhancement;
using Carbon.Items.Catalog.Tools;
using Carbon.Progression.Actors;

namespace Carbon.Application.World.Inventory;

/// <summary>
/// The inventory rules behind the player's inventory commands (audit SOLID-1, extracted from
/// <see cref="AuthoritativeWorld"/>): crafting at a station, moving/equipping, enhancing at a forge, dropping, and
/// plus the harvest-tier lookup; slot rules live in <see cref="InventorySlotRules"/>, station lookups in
/// <see cref="CraftingVenueQuery"/> and loot pickup in <see cref="GroundLootPickupService"/>. Each mutation records the slots it changed
/// so the caller can replicate them; stats, experience, persistence and replies stay with the world. Called only under
/// the world lock.
/// </summary>
internal sealed class InventoryService
{
    private readonly ushort _tickRate;
    private readonly WorldSimulation _simulation;
    private readonly IGameplayEntropy _entropy;
    private readonly Func<ItemRules> _itemRules;
    private readonly Func<GameEconomy?> _economy;
    private readonly Func<ulong> _currentTick;
    private readonly GroundLootService _groundLoot;
    private readonly OutboundTickBuffer _outbound;
    private readonly Action<PlayerState> _markInventoryDirty;
    private ulong _enhancementAttempts;
    private ulong _enchantAttempts;
    private ulong _gemCuts;

    /// <summary>Initializes a new instance of the <see cref="InventoryService"/> class.</summary>
    public InventoryService(
        WorldSimulation simulation,
        BuildingGrid buildings,
        float tileSize,
        IGameplayEntropy entropy,
        Func<ItemRules> itemRules,
        Func<GameEconomy?> economy,
        Func<ulong> currentTick,
        Func<Vector2, float, NpcCapabilities, bool> hasNearbyNpc,
        GroundLootService groundLoot,
        OutboundTickBuffer outbound,
        Action<PlayerState> markInventoryDirty,
        ushort tickRate = 30)
    {
        _tickRate = tickRate == 0 ? (ushort)30 : tickRate;
        _simulation = simulation ?? throw new ArgumentNullException(nameof(simulation));
        _entropy = entropy ?? throw new ArgumentNullException(nameof(entropy));
        _itemRules = itemRules ?? throw new ArgumentNullException(nameof(itemRules));
        _economy = economy ?? throw new ArgumentNullException(nameof(economy));
        _currentTick = currentTick ?? throw new ArgumentNullException(nameof(currentTick));
        this.Venues = new CraftingVenueQuery(buildings, tileSize, hasNearbyNpc);
        _groundLoot = groundLoot ?? throw new ArgumentNullException(nameof(groundLoot));
        _outbound = outbound ?? throw new ArgumentNullException(nameof(outbound));
        _markInventoryDirty = markInventoryDirty ?? throw new ArgumentNullException(nameof(markInventoryDirty));
    }

    /// <summary>Gets the crafting, forge and repair stations in reach of a position.</summary>
    public CraftingVenueQuery Venues { get; }

    /// <summary>Gets the harvest tier of the item in <paramref name="slotIndex"/> (0 for an empty slot, non-tool or an item above <paramref name="playerLevel"/>).</summary>
    public byte ResolveHarvestTier(InventoryContainer inventory, byte slotIndex, ushort playerLevel)
    {
        ArgumentNullException.ThrowIfNull(inventory);
        if (slotIndex < inventory.Capacity)
        {
            ItemSlot slot = ToolUsagePolicy.GetWieldable(_itemRules(), inventory.GetSlot(slotIndex), playerLevel);
            if (!slot.IsEmpty && _itemRules().Items.TryGet(slot.ItemId, out ItemArchetype? def))
            {
                return def.HarvestTier;
            }
        }

        return 0;
    }

    /// <summary>
    /// Repairs ONE item (ADR-028): finds the venue's tier in reach, then <see cref="RepairWorkshop"/> checks the item,
    /// tier, materials and fee and spends them exactly once. Records the changed slots in <paramref name="modified"/>.
    /// On refusal nothing changed.
    /// </summary>
    public RepairAttempt Repair(
        PlayerState state,
        ushort slotIndex,
        ushort expectedItemId,
        byte steps,
        RepairVenue venue,
        Vector2 playerPos,
        List<(ushort SlotIndex, ItemSlot Slot)> modified)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(modified);
        modified.Clear();
        if (slotIndex >= state.Inventory.Capacity)
        {
            return RepairAttempt.Refused(RepairError.InvalidRequest);
        }

        RepairTable table = _itemRules().Repair;
        ReadOnlySpan<ItemSlot> before = state.Inventory.Slots;
        Span<ItemSlot> beforeSnap = stackalloc ItemSlot[before.Length];
        before.CopyTo(beforeSnap);

        ulong tick = _currentTick();
        int tier = this.Venues.GetRepairStationTier(playerPos, venue, table);
        RepairAttempt attempt = RepairWorkshop.TryRepair(table, state.Wallet, state.Inventory, slotIndex, expectedItemId, steps, venue, tier, tick);
        if (!attempt.IsOk)
        {
            return attempt;
        }

        InventorySlotRules.CollectModifiedSlots(beforeSnap, state.Inventory.Slots, modified);
        return attempt;
    }

    /// <summary>
    /// Crafts <paramref name="recipe"/> up to <paramref name="quantity"/> times into the bag (through the economy checkout
    /// when there is one). What the bag is short of comes from the plain stacks of the chests <paramref name="storage"/>
    /// reaches (ADR-123). Fails with <see cref="OpStatus.OutOfRange"/> away from its station, or with the first craft's
    /// failure when nothing could be crafted.
    /// </summary>
    public OpStatus Craft(
        PlayerState state,
        CraftingRecipe recipe,
        ushort quantity,
        Vector2 playerPos,
        List<(ushort SlotIndex, ItemSlot Slot)> modified,
        out int crafted,
        ChestService? storage = null)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(recipe);
        ArgumentNullException.ThrowIfNull(modified);
        crafted = 0;

        // recipes.json rules: the station must be nearby; character level gates both unlock and skill (no crafting
        // skills are tracked yet, so the character level stands in for the recipe's skill level).
        if (!this.Venues.IsCraftingStationAvailable(recipe.Station, playerPos))
        {
            return OpStatus.OutOfRange;
        }

        ItemRules rules = _itemRules();
        GameEconomy? economy = _economy();
        CraftContext context = new(recipe.Station, ushort.MaxValue, ushort.MaxValue);
        int bagLimit = Math.Min(PlayerInventoryLayout.BagLimit, state.Inventory.Capacity);
        modified.Clear();
        ReadOnlySpan<ItemSlot> beforeSlots = state.Inventory.Slots;
        Span<ItemSlot> beforeSnapshot = stackalloc ItemSlot[beforeSlots.Length];
        beforeSlots.CopyTo(beforeSnapshot);

        if (storage is not null)
        {
            (int anchorX, int anchorY) = storage.StationAnchorLocked(state);
            storage.FindInReachLocked(state, anchorX, anchorY);
        }

        CraftOutcome firstFailure = CraftOutcome.Ok;
        int[] missing = storage is null ? [] : new int[recipe.Ingredients.Count];
        for (int q = 0; q < quantity; q++)
        {
            // Outputs, the fee and all-or-nothing are the bag craft's: it only asks the bag for what the bag pays.
            CraftingRecipe fromBag = storage is null ? recipe : SplitBetweenBagAndStorage(recipe, state.Inventory.Slots[..bagLimit], storage, missing);
            CraftOutcome result = economy is not null
                ? economy.Checkout.TryCraft(state.Wallet, state.Inventory, recipe, context, _currentTick(), bagLimit, fromBag)
                : RecipeMatcher.TryCraft(state.Inventory, fromBag, rules.ItemCatalog, context, bagLimit);
            if (!result.IsOk)
            {
                firstFailure = result;
                break;
            }

            for (int i = 0; !ReferenceEquals(fromBag, recipe) && i < missing.Length; i++)
            {
                if (missing[i] > 0)
                {
                    _ = storage!.TakeFromReachLocked(recipe.Ingredients[i].ItemId, missing[i]);
                }
            }

            crafted++;
        }

        if (crafted == 0)
        {
            return firstFailure.Status;
        }

        InventorySlotRules.CollectModifiedSlots(beforeSnapshot, state.Inventory.Slots, modified);
        return OpStatus.Ok;
    }

    // The recipe as the bag has to pay it, with what the chests pay left in `missing`. The recipe itself when the bag
    // pays all, or when bag and chests together are short, so the craft refuses as it always did.
    private static CraftingRecipe SplitBetweenBagAndStorage(
        CraftingRecipe recipe, ReadOnlySpan<ItemSlot> bag, ChestService storage, int[] missing)
    {
        RecipeIngredient[]? fromBag = null;
        for (int i = 0; i < recipe.Ingredients.Count; i++)
        {
            RecipeIngredient ingredient = recipe.Ingredients[i];

            // An item listed twice is paid for twice, from the same bag and the same chests.
            int before = 0;
            for (int j = 0; j < i; j++)
            {
                before += recipe.Ingredients[j].ItemId == ingredient.ItemId ? recipe.Ingredients[j].Quantity : 0;
            }

            int inBag = Math.Max(0, InventoryContainer.CountItem(bag, ingredient.ItemId) - before);
            missing[i] = Math.Max(0, ingredient.Quantity - inBag);
            if (missing[i] == 0)
            {
                continue;
            }

            int stillShort = Math.Max(0, before + ingredient.Quantity - InventoryContainer.CountItem(bag, ingredient.ItemId));
            if (storage.CountInReachLocked(ingredient.ItemId) < stillShort)
            {
                return recipe;
            }

            if (fromBag is null)
            {
                fromBag = new RecipeIngredient[recipe.Ingredients.Count];
                for (int j = 0; j < fromBag.Length; j++)
                {
                    fromBag[j] = recipe.Ingredients[j];
                }
            }

            fromBag[i] = ingredient with { Quantity = ingredient.Quantity - missing[i] };
        }

        return fromBag is null ? recipe : recipe with { Ingredients = fromBag };
    }

    /// <summary>
    /// Runs one slot command (move, drop, split, destroy, sort) and records the changed slots in <paramref name="modified"/>.
    /// A command whose <see cref="InventorySlotCommand.ExpectedItemId"/> no longer matches its source slot is
    /// <see cref="OpStatus.Conflict"/> and changes nothing (ADR-020 D2).
    /// </summary>
    public OpStatus Execute(PlayerState state, in InventorySlotCommand command, Vector2 playerPos, List<(ushort SlotIndex, ItemSlot Slot)> modified)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(modified);
        modified.Clear();
        if (command.Kind != InventorySlotCommandKind.Sort && command.SlotA < state.Inventory.Capacity)
        {
            ItemSlot source = state.Inventory.GetSlot(command.SlotA);
            if (command.ExpectedItemId != 0 && !source.IsEmpty && source.ItemId != command.ExpectedItemId)
            {
                return OpStatus.Conflict;
            }
        }

        return command.Kind switch
        {
            InventorySlotCommandKind.Move => InventorySlotRules.Move(_itemRules(), state.Inventory, command.SlotA, command.SlotB, ushort.MaxValue, modified),
            InventorySlotCommandKind.Drop => this.Drop(state, command.SlotA, command.Quantity, playerPos, modified),
            InventorySlotCommandKind.Split => InventorySlotRules.Split(_itemRules(), state.Inventory, command.SlotA, command.SlotB, command.Quantity, modified),
            InventorySlotCommandKind.Destroy => InventorySlotRules.Destroy(state.Inventory, command.SlotA, command.Quantity, modified),
            InventorySlotCommandKind.Sort => InventorySlotRules.Sort(_itemRules(), state.Inventory, modified),
            _ => OpStatus.Invalid,
        };
    }

    /// <summary>
    /// Runs one forge enhancement attempt on the item in <paramref name="slotIndex"/> (ADR-024): requires a forge in reach,
    /// then <see cref="ForgeEnhancer"/> checks every cost, spends the gold fee, materials and the optional protection
    /// scroll exactly once, rolls on the server's deterministic stream and writes the outcome. Returns
    /// <see cref="OpStatus.Ok"/> once the attempt ran (<paramref name="attempt"/> tells the outcome;
    /// <paramref name="experience"/> is what a success earns), or the reason nothing was spent.
    /// <paramref name="deterministicRollSeed"/> (tests) is mixed into the roll stream when non-zero.
    /// </summary>
    public OpStatus Upgrade(
        PlayerState state,
        ushort slotIndex,
        ushort protectionItemId,
        Vector2 playerPos,
        uint deterministicRollSeed,
        List<(ushort SlotIndex, ItemSlot Slot)> modified,
        out ForgeAttempt attempt,
        out uint experience)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(modified);
        attempt = ForgeAttempt.Rejected(OpStatus.Invalid);
        experience = 0U;
        if (!this.Venues.IsNearForgeStation(playerPos))
        {
            attempt = ForgeAttempt.Rejected(OpStatus.OutOfRange);
            return OpStatus.OutOfRange;
        }

        if (slotIndex >= state.Inventory.Capacity)
        {
            return OpStatus.Invalid;
        }

        modified.Clear();
        ReadOnlySpan<ItemSlot> before = state.Inventory.Slots;
        Span<ItemSlot> beforeSnap = stackalloc ItemSlot[before.Length];
        before.CopyTo(beforeSnap);

        ulong tick = _currentTick();
        ulong nonce = ++_enhancementAttempts ^ ((ulong)deterministicRollSeed << 32);
        DeterministicRandom random = ForgeEnhancer.CreateRandom(_entropy.KeyAt(tick), tick, state.Session.PlayerNetworkId, nonce);
        attempt = ForgeEnhancer.TryEnhance(_itemRules(), state.Wallet, state.Inventory, slotIndex, protectionItemId, ref random, tick);
        if (attempt.Status != OpStatus.Ok)
        {
            return attempt.Status;
        }

        if (attempt.Outcome == EnhancementOutcome.Success)
        {
            experience = (uint)(20 + (attempt.NewLevel * 5));
        }

        InventorySlotRules.CollectModifiedSlots(beforeSnap, state.Inventory.Slots, modified);
        return OpStatus.Ok;
    }

    /// <summary>
    /// Runs one Enchanting panel action on the item in <paramref name="slotIndex"/> (ADR-052): requires a forge in reach,
    /// then <see cref="Enchanter"/> checks the scroll, the line cap, the pool and the gold, spends the gold and the scroll
    /// exactly once and rolls on the server's deterministic stream (ADR-026). A refusal spends nothing.
    /// </summary>
    public EnchantAttempt Enchant(
        PlayerState state,
        ushort slotIndex,
        ushort expectedItemId,
        EnchantAction action,
        ushort scrollItemId,
        byte lineIndex,
        Vector2 playerPos,
        List<(ushort SlotIndex, ItemSlot Slot)> modified)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(modified);
        if (!this.Venues.IsNearForgeStation(playerPos))
        {
            return EnchantAttempt.Refused(EnchantError.OutOfRange, action);
        }

        if (slotIndex >= state.Inventory.Capacity)
        {
            return EnchantAttempt.Refused(EnchantError.InvalidRequest, action);
        }

        modified.Clear();
        ReadOnlySpan<ItemSlot> before = state.Inventory.Slots;
        Span<ItemSlot> beforeSnap = stackalloc ItemSlot[before.Length];
        before.CopyTo(beforeSnap);

        ulong tick = _currentTick();
        DeterministicRandom random = Enchanter.CreateRandom(_entropy.KeyAt(tick), tick, state.Session.PlayerNetworkId, ++_enchantAttempts);
        EnchantAttempt attempt = Enchanter.TryApply(
            _itemRules(), state.Wallet, state.Inventory, slotIndex, expectedItemId, action, scrollItemId, lineIndex, ref random, tick);
        if (attempt.IsOk)
        {
            InventorySlotRules.CollectModifiedSlots(beforeSnap, state.Inventory.Slots, modified);
        }

        return attempt;
    }

    /// <summary>
    /// Runs one socket action (ADR-093, ADR-099): requires a forge in reach, then <see cref="GemWorkshop"/> checks and
    /// applies it. Only a cut rolls, on the server's deterministic stream (ADR-026). A refusal spends nothing.
    /// </summary>
    public SocketAttempt Socket(
        PlayerState state,
        SocketAction action,
        ushort slotIndex,
        byte socketIndex,
        ushort gemSlotIndex,
        Vector2 playerPos,
        List<(ushort SlotIndex, ItemSlot Slot)> modified)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(modified);
        if (!this.Venues.IsNearForgeStation(playerPos))
        {
            return new SocketAttempt(SocketError.OutOfRange);
        }

        modified.Clear();
        ReadOnlySpan<ItemSlot> before = state.Inventory.Slots;
        Span<ItemSlot> beforeSnap = stackalloc ItemSlot[before.Length];
        before.CopyTo(beforeSnap);

        ulong tick = _currentTick();
        DeterministicRandom random = GemWorkshop.CreateRandom(_entropy.KeyAt(tick), tick, state.Session.PlayerNetworkId, ++_gemCuts);
        SocketAttempt attempt = GemWorkshop.TryApply(
            _itemRules(), state.Wallet, state.Inventory, action, slotIndex, socketIndex, gemSlotIndex, ref random, tick);
        if (attempt.IsOk)
        {
            InventorySlotRules.CollectModifiedSlots(beforeSnap, state.Inventory.Slots, modified);
        }

        return attempt;
    }

    /// <summary>
    /// Drops all of a slot (or <paramref name="quantity"/> of it) as ground loot just beside the player; the player's own
    /// auto-collect ignores it until they walk away (they can still pick it up with the interact key).
    /// </summary>
    public OpStatus Drop(PlayerState state, ushort slotIndex, int quantity, Vector2 playerPos, List<(ushort SlotIndex, ItemSlot Slot)> modified)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(modified);
        if (slotIndex >= state.Inventory.Capacity)
        {
            return OpStatus.Invalid;
        }

        ItemSlot slot = state.Inventory.GetSlot(slotIndex);
        if (slot.IsEmpty)
        {
            return OpStatus.NotFound;
        }

        int dropQty = quantity <= 0 || quantity >= slot.Quantity ? slot.Quantity : quantity;
        ItemSlot dropStack = slot with { Quantity = dropQty };
        ItemSlot remainder = slot.Quantity > dropQty ? slot with { Quantity = slot.Quantity - dropQty } : ItemSlot.Empty;
        state.Inventory.SetSlot(slotIndex, in remainder);

        modified.Clear();
        modified.Add((slotIndex, remainder));
        // Same ground rules as kill loot (economy.json → groundLoot): reserved for the dropper, then anyone's, then gone.
        GroundLootConfig rules = _economy()?.Config.GroundLoot ?? new GroundLootConfig();
        LootClaim claim = LootClaim.FromRules(
            rules,
            state.Session.CharacterId,
            state.Session.PlayerNetworkId,
            _currentTick(),
            _tickRate,
            clearOwnerWhenUnprotected: false);
        _groundLoot.SpawnDropped(playerPos + new Vector2(28f, 6f), in dropStack, in claim);
        return OpStatus.Ok;
    }

    /// <summary>
    /// Slowly mends damaged durable items in <paramref name="observer"/>'s inventory while near a friendly settlement NPC,
    /// queueing slot updates and marking persistence dirty once if any slot changed (audit SRP-10).
    /// </summary>
    /// <param name="observer">Player whose inventory is inspected.</param>
    /// <param name="durabilityPerPulse">Durability points restored per mend pulse.</param>
    /// <returns><see langword="true"/> when at least one slot was mended.</returns>
    public bool MendNearbyEquipment(PlayerState observer, float durabilityPerPulse = 12f)
    {
        ArgumentNullException.ThrowIfNull(observer);
        ItemRules rules = _itemRules();
        bool anyMended = false;
        for (int sIdx = 0; sIdx < observer.Inventory.Capacity; sIdx++)
        {
            ItemSlot curSlot = observer.Inventory.GetSlot(sIdx);
            if (curSlot.IsEmpty || !rules.Items.TryGet(curSlot.ItemId, out ItemArchetype? itemDef))
            {
                continue;
            }

            float effectiveMaxDur = ItemEnhancementPolicy.GetEffectiveMaxDurability(rules, itemDef, curSlot.UpgradeLevel);
            if (effectiveMaxDur <= 0f || curSlot.Durability >= effectiveMaxDur)
            {
                continue;
            }

            float mendedDur = MathF.Min(effectiveMaxDur, curSlot.Durability + durabilityPerPulse);
            ItemSlot repaired = curSlot with { Durability = mendedDur };
            observer.Inventory.SetSlot(sIdx, in repaired);
            _outbound.Pending.SlotChanges.Add(new OutboundSlotChange(observer.Session.ConnectionId, (ushort)sIdx, repaired));
            anyMended = true;
        }

        if (anyMended)
        {
            _markInventoryDirty(observer);
        }

        return anyMended;
    }
}

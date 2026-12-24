// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Contracts.Common;
using Carbon.Contracts.Entities;
using Carbon.Contracts.Items;
using Carbon.Contracts.Maps;
using Carbon.Desktop.Abstractions.Configuration.Synced;
using Carbon.Desktop.Abstractions.Hud;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World;
using Carbon.Items.Containers;

namespace Carbon.Desktop.Networking.Session;

/// <summary>
/// Says why an action was refused: one line for a <see cref="MutationResult"/> of a request nobody waits for, and one
/// for ground loot the bag cannot take, which the server leaves on the ground without a reply. A line shown recently is
/// held back.
/// </summary>
/// <param name="notify">Queues a notice for the HUD; called from any thread.</param>
/// <param name="milliseconds">A monotonic clock.</param>
internal sealed class RefusalNotices(Action<HudNotice> notify, Func<long> milliseconds)
{
    /// <summary>The same line is not repeated within this time.</summary>
    internal const long RepeatMilliseconds = 2_000;

    /// <summary>An automatic pickup warns at most once in this time.</summary>
    internal const long AutoPickupMilliseconds = 30_000;

    /// <summary>World pixels within which the server collects a drop by itself.</summary>
    private const float AutoPickupRadius = 32f;

    private readonly Action<HudNotice> _notify = notify ?? throw new ArgumentNullException(nameof(notify));
    private readonly Func<long> _milliseconds = milliseconds ?? throw new ArgumentNullException(nameof(milliseconds));
    private readonly Dictionary<string, long> _shown = new(StringComparer.Ordinal);
    private long _autoWarned = -AutoPickupMilliseconds;

    /// <summary>Gets the text key of a refused request, or <see langword="null"/> when this class says nothing about it.</summary>
    public static string? KeyFor(ushort requestOpCode, OpStatus status)
    {
        if (status == OpStatus.Ok || ActionOf(requestOpCode) is not { } action)
        {
            return null;
        }

        return (action, status) switch
        {
            (_, OpStatus.RateLimited) => RequestRejections.TooFastKey,
            (_, OpStatus.InventoryFull) => "refusal.bag_full",
            ("craft", OpStatus.OutOfRange) => "refusal.craft.out_of_range",
            ("craft", OpStatus.Conflict) => "refusal.craft.conflict",
            ("craft", OpStatus.Forbidden) => "refusal.craft.forbidden",
            ("move", OpStatus.Invalid) => "refusal.move.invalid",
            ("move", OpStatus.Conflict) => "refusal.move.conflict",
            ("drop", OpStatus.Forbidden) => "refusal.drop.forbidden",
            ("place", OpStatus.Forbidden) => "refusal.place.forbidden",
            ("place", OpStatus.Conflict) => "refusal.place.conflict",
            ("place", OpStatus.Invalid) => "refusal.place.invalid",
            ("demolish" or "uninstall" or "roof", OpStatus.Forbidden) => "refusal.structure.forbidden",
            ("demolish" or "uninstall" or "repair", OpStatus.Conflict) => "refusal.structure.conflict",
            ("demolish" or "uninstall" or "repair", OpStatus.Invalid) => "refusal.structure.invalid",
            ("repair", OpStatus.Forbidden) => "refusal.structure.forbidden",
            ("door", OpStatus.Forbidden) => "refusal.door.forbidden",
            ("portal", OpStatus.NotFound) => "refusal.portal.not_found",
            ("portal", OpStatus.Invalid) => "refusal.portal.invalid",
            ("furnace", OpStatus.Conflict) => "refusal.furnace.conflict",
            (_, OpStatus.Forbidden) => "refusal.forbidden",
            (_, OpStatus.NotFound) => "refusal.not_found",
            (_, OpStatus.Conflict) => "refusal.conflict",
            (_, OpStatus.OutOfRange) => "refusal.out_of_range",
            _ => "refusal.invalid",
        };
    }

    /// <summary>Takes a reply (network thread); replies to other requests are left to their waiters.</summary>
    public void OnResult(MutationResult result)
    {
        ArgumentNullException.ThrowIfNull(result);
        if (KeyFor(result.RequestOpCode, result.Status) is string key)
        {
            this.Show(key);
        }
    }

    /// <summary>Warns that the bag is full when the player asks for a drop that does not fit.</summary>
    public void CheckPickup(IReadOnlyList<RemoteEntityView> entities, ulong lootNetworkId, InventoryContainer inventory, SyncedItemCatalog items)
    {
        for (int i = 0; i < entities.Count; i++)
        {
            RemoteEntityView loot = entities[i];
            if (loot.NetworkId == lootNetworkId && !LootRoom.Fits(inventory.Slots, items.GetMaxStackSize(loot.ArchetypeId), in loot))
            {
                this.Show("refusal.bag_full");
                return;
            }
        }
    }

    /// <summary>Warns, rarely, when the player stands on a drop that the automatic pickup cannot take.</summary>
    public void CheckAutoPickup(IReadOnlyList<RemoteEntityView> entities, Vector2 position, InventoryContainer inventory, SyncedItemCatalog items)
    {
        long now = _milliseconds();
        if (now - _autoWarned < AutoPickupMilliseconds)
        {
            return;
        }

        for (int i = 0; i < entities.Count; i++)
        {
            RemoteEntityView loot = entities[i];
            if (loot.Kind == EntityKind.LootDrop &&
                !loot.IsLootLocked &&
                Vector2.DistanceSquared(position, loot.Position) <= AutoPickupRadius * AutoPickupRadius &&
                !LootRoom.Fits(inventory.Slots, items.GetMaxStackSize(loot.ArchetypeId), in loot))
            {
                _autoWarned = now;
                this.Show("refusal.bag_full");
                return;
            }
        }
    }

    private static string? ActionOf(ushort requestOpCode) => requestOpCode switch
    {
        ItemOpCode.CraftItem => "craft",
        ItemOpCode.MoveInventorySlot or ItemOpCode.SplitInventorySlot or ItemOpCode.SortInventory => "move",
        ItemOpCode.DropInventoryItem => "drop",
        EntityOpCode.PickupLoot => "pickup",
        ItemOpCode.ChestOpen => "chest",
        ItemOpCode.TraderOpen => "trader",
        ItemOpCode.FurnaceOpen or ItemOpCode.FurnaceTransfer => "furnace",
        MapOpCode.StructurePlace or MapOpCode.StructurePlaceBatch => "place",
        MapOpCode.RoofToggle => "roof",
        MapOpCode.StructureDemolish => "demolish",
        MapOpCode.DoorToggle => "door",
        MapOpCode.StructureRepair => "repair",
        MapOpCode.StructureUninstall => "uninstall",
        MapOpCode.PortalInteract => "portal",
        _ => null,
    };

    private void Show(string key)
    {
        long now = _milliseconds();
        lock (_shown)
        {
            if (_shown.TryGetValue(key, out long last) && now - last < RepeatMilliseconds)
            {
                return;
            }

            _shown[key] = now;
        }

        _notify(HudNotice.Warning(GameText.Get(key)));
    }
}

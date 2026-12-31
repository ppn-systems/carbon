// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Contracts.Common;
using Carbon.Contracts.Entities;
using Carbon.Contracts.Entities.Presence;
using Carbon.Contracts.Items;
using Carbon.Contracts.Maps;
using Carbon.Desktop.Abstractions.Configuration.Synced;
using Carbon.Desktop.Abstractions.Hud;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Abstractions.World.Views;
using Carbon.Desktop.Networking.Core;
using Carbon.Desktop.Networking.Core.Transport;
using Carbon.Desktop.Networking.Player.Activities;
using Carbon.Items.Containers;
using Nalix.Codec.ProtocolFrames;
using Nalix.SDK.Transport;
using Nalix.SDK.Transport.Extensions;

namespace Carbon.Desktop.Networking.Session;

/// <summary>
/// Says why an action was refused: one line for a <see cref="MutationResult"/> of a request nobody waits for, and one
/// for ground loot the bag cannot take, which the server leaves on the ground without a reply. A line shown recently is
/// held back.
/// </summary>
/// <param name="notify">Queues a notice for the HUD; called from any thread.</param>
/// <param name="milliseconds">A monotonic clock.</param>
internal sealed class RefusalNotices(Action<HudNotice> notify, Func<long> milliseconds) : SessionFeature
{
    /// <summary>The same line is not repeated within this time.</summary>
    internal const long RepeatMilliseconds = 2_000;

    /// <summary>An automatic pickup warns at most once in this time.</summary>
    internal const long AutoPickupMilliseconds = 30_000;

    /// <summary>World pixels within which the server collects a drop by itself.</summary>
    private const float AutoPickupRadius = 32f;

    private const string BagFull = "bag_full";
    private const string CryptChestShut = "chest.locked_by_boss";
    private const string SeaChestShut = "chest.sea_guarded";

    private readonly Action<HudNotice> _notify = notify ?? throw new ArgumentNullException(nameof(notify));
    private readonly Func<long> _milliseconds = milliseconds ?? throw new ArgumentNullException(nameof(milliseconds));
    private readonly Dictionary<string, long> _shown = new(StringComparer.Ordinal);
    private long _autoWarned = -AutoPickupMilliseconds;

    /// <summary>Gets or sets whether the chest last asked for lies under the sea, which is shut for its own reason (ADR-211).</summary>
    public Func<bool> AskedSeaChest { get; set; } = static () => false;

    /// <summary>Gets the text key of a refused request, or <see langword="null"/> when this class says nothing about it.</summary>
    public static string? KeyFor(ushort requestOpCode, OpStatus status)
    {
        if (status == OpStatus.Ok || ActionOf(requestOpCode) is not { } action)
        {
            return null;
        }

        return (action, status) switch
        {
            ("shrine", OpStatus.RateLimited) => "refusal.shrine.limit",
            ("shrine", OpStatus.Conflict) => "refusal.shrine.used",
            ("chest", OpStatus.Conflict) => CryptChestShut,
            ("chest", OpStatus.Forbidden) => "chest.error.not_yours",
            ("chest_transfer", OpStatus.Conflict) => "chest.error.not_moved",
            ("chest_transfer", OpStatus.Forbidden) => "chest.error.transfer_forbidden",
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
            _ => RequestRejections.InvalidKey,
        };
    }

    /// <summary>Takes a reply (network thread); replies to other requests are left to their waiters.</summary>
    public void OnResult(MutationResult result)
    {
        ArgumentNullException.ThrowIfNull(result);
        if (KeyFor(result.RequestOpCode, result.Status) is string key)
        {
            if (key == CryptChestShut && this.AskedSeaChest())
            {
                key = SeaChestShut;
            }

            this.Show(key);
        }
    }

    /// <summary>
    /// Takes a fishing line's ending (network thread). A catch that did not fit and the drop it leaves at the fisher's
    /// feet are one event, so either bag-full line holds the other back.
    /// </summary>
    public void OnFishing(string key)
    {
        if (key == FishingSession.BagFullKey)
        {
            _autoWarned = _milliseconds();
            this.Show(key, BagFull);
        }
        else
        {
            _notify(HudNotice.Warning(GameText.Get(key)));
        }
    }

    /// <summary>
    /// Takes a directive (network thread): a request sent without waiting for a reply and refused by the rate limit, or for
    /// a value out of its bounds, has no other answer. A request that waits for its reply says it itself.
    /// </summary>
    public void OnDirective(Directive directive)
    {
        ArgumentNullException.ThrowIfNull(directive);
        if (!OneWayRequests.Includes((ushort)directive.Arg0))
        {
            return;
        }

        if (RequestRejections.IsForRate(directive.Reason))
        {
            this.Show(RequestRejections.TooFastKey);
        }
        else if (RequestRejections.IsMalformed(directive.Reason))
        {
            this.Show(RequestRejections.InvalidKey);
        }
    }

    /// <summary>Warns that the bag is full when the player asks for a drop that does not fit.</summary>
    public void CheckPickup(IReadOnlyList<RemoteEntityView> entities, ulong lootNetworkId, InventoryContainer inventory, SyncedItemCatalog items)
    {
        for (int i = 0; i < entities.Count; i++)
        {
            RemoteEntityView loot = entities[i];
            if (loot.NetworkId == lootNetworkId && !LootRoom.Fits(inventory.Slots, items.Rules.GetMaxStackSize(loot.ArchetypeId), in loot))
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
                !LootRoom.Fits(inventory.Slots, items.Rules.GetMaxStackSize(loot.ArchetypeId), in loot))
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
        ItemOpCode.AddCreativeItem or ItemOpCode.SetCreativeSlot or ItemOpCode.ClearCreativeBackpack => "creative",
        ItemOpCode.MoveInventorySlot or ItemOpCode.SplitInventorySlot or ItemOpCode.SortInventory => "move",
        ItemOpCode.DropInventoryItem => "drop",
        ItemOpCode.DestroyInventoryItem => "destroy",
        EntityOpCode.PickUpLoot => "pickup",
        ItemOpCode.OpenChest => "chest",
        ItemOpCode.TransferChestItem => "chest_transfer",
        ItemOpCode.QuickStackItems => "quick_stack",
        ItemOpCode.OpenTrader => "trader",
        ItemOpCode.RequestPlayerTrade or ItemOpCode.AnswerPlayerTrade or ItemOpCode.SetPlayerTradeOffer or ItemOpCode.LockPlayerTrade or ItemOpCode.UnlockPlayerTrade or
            ItemOpCode.ConfirmPlayerTrade or ItemOpCode.CancelPlayerTrade => "player_trade",
        ItemOpCode.OpenFurnace or ItemOpCode.TransferFurnaceItem => "furnace",
        MapOpCode.PlaceStructure or MapOpCode.PlaceStructureBatch => "place",
        MapOpCode.SetNoRoofZone => "roof",
        MapOpCode.DemolishStructure => "demolish",
        MapOpCode.ToggleDoor => "door",
        MapOpCode.RepairStructure => "repair",
        MapOpCode.UninstallStructure => "uninstall",
        MapOpCode.UsePortal => "portal",
        MapOpCode.PrayAtShrine => "shrine",
        _ => null,
    };

    private void Show(string key) => this.Show(key, key == "refusal.bag_full" ? BagFull : key);

    // Lines of one group are one message to the player.
    private void Show(string key, string group)
    {
        long now = _milliseconds();
        lock (_shown)
        {
            if (_shown.TryGetValue(group, out long last) && now - last < RepeatMilliseconds)
            {
                return;
            }

            _shown[group] = now;
        }

        _notify(HudNotice.Warning(GameText.Get(key)));
    }

    /// <inheritdoc/>
    public override void Subscribe(TcpSession tcp, CompositeSubscription subscriptions)
    {
        subscriptions.Add(tcp.On<MutationResult>(this.OnResult));
        subscriptions.Add(tcp.On<Directive>(this.OnDirective));
    }
}

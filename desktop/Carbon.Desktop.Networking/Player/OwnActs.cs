// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Entities.Presence;
using Carbon.Contracts.Items.Inventory;
using Carbon.Contracts.Maps.Farming;
using Carbon.Desktop.Abstractions.Configuration.Synced;
using Carbon.Desktop.Abstractions.World.Combat;
using Carbon.Desktop.Networking.Session;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;

namespace Carbon.Desktop.Networking.Player;

/// <summary>
/// The player's own act (ADR-135): which act a click is, and the pose it starts at once, before the server answers.
/// The others are told the act by the server. It is a picture only; nothing waits for it.
/// </summary>
internal sealed class OwnActs
{
    private readonly ReplicatedWorld _world;
    private readonly LocalAvatar _avatar;
    private readonly LocalActionState _action;
    private readonly InventoryBag _bag;
    private readonly SyncedItemCatalog _items;
    private readonly SyncedFoodCatalog _foods;

    /// <summary>Initializes the acts.</summary>
    public OwnActs(
        ReplicatedWorld world,
        LocalAvatar avatar,
        LocalActionState action,
        InventoryBag bag,
        SyncedItemCatalog items,
        SyncedFoodCatalog foods)
    {
        _world = world ?? throw new ArgumentNullException(nameof(world));
        _avatar = avatar ?? throw new ArgumentNullException(nameof(avatar));
        _action = action ?? throw new ArgumentNullException(nameof(action));
        _bag = bag ?? throw new ArgumentNullException(nameof(bag));
        _items = items ?? throw new ArgumentNullException(nameof(items));
        _foods = foods ?? throw new ArgumentNullException(nameof(foods));
    }

    /// <summary>Gets the direction the hero faces.</summary>
    public Vector2 Facing => _action.Facing;

    /// <summary>Turns the hero towards <paramref name="aim"/>, a unit vector, whether or not an act follows.</summary>
    public void Turn(Vector2 aim)
    {
        _action.AimDirection = aim;
        _action.Facing = aim;
    }

    /// <summary>
    /// Poses the hero for the primary action with what the hand holds, towards where they turned. A shot is posed as its
    /// cast is for everybody else, and a use that is no act (a scroll, a map, a horn) by the own hero alone.
    /// </summary>
    public void BeginPrimaryAction()
    {
        ItemSlot slot = this.HeldSlot();
        _ = _items.Rules.Items.TryGet(slot.ItemId, out ItemArchetype? held);
        if (held is { Category: ItemCategory.Weapon, ProjectileSpeed: > 0f })
        {
            this.Pose(ActionAnimationRules.ResolveActionKind(held), slot.ItemId, _action.AimDirection);
            return;
        }

        PlayerAct act = this.OfPrimaryAction(held);
        if (act == PlayerAct.None)
        {
            this.Pose(ActionAnimationKind.ConsumeItem, slot.ItemId, _action.AimDirection);
            return;
        }

        this.BeginAimed(act, _action.AimDirection, onTile: held?.Category == ItemCategory.Placeable);
    }

    /// <summary>Gets the act of the primary action with <paramref name="held"/> in the hand (<see cref="ItemActRules"/>).</summary>
    public PlayerAct OfPrimaryAction(ItemArchetype? held)
    {
        if (held is null)
        {
            return ItemActRules.OfHeld(held, null, isMeal: false);
        }

        _ = _items.Rules.ItemCatalog.TryGet(held.Id, out ItemCatalogEntry? entry);
        return ItemActRules.OfHeld(held, entry, _foods.TryGet(_items, held.Id, out _));
    }

    /// <summary>Gets what a farm request is.</summary>
    public static PlayerAct OfFarm(FarmActionKind action) => action switch
    {
        FarmActionKind.Plant => PlayerAct.Sow,
        FarmActionKind.Water => PlayerAct.Pour,
        FarmActionKind.Harvest => PlayerAct.Pluck,
        FarmActionKind.Clear => PlayerAct.Till, // pulled up with the hoe
        FarmActionKind.None or _ => PlayerAct.None,
    };

    /// <summary>Starts an act where the player stands, facing as they do.</summary>
    public void Begin(PlayerAct act, bool mends = false) => this.BeginAimed(act, _action.Facing, mends: mends);

    /// <summary>Starts an act on a tile; a hammer that <paramref name="mends"/> strikes twice.</summary>
    public void BeginAtTile(PlayerAct act, int tileX, int tileY, bool mends = false)
    {
        float size = _avatar.TileSize;
        this.BeginAimed(act, new Vector2((tileX + 0.5f) * size, (tileY + 0.5f) * size) - _avatar.Position, onTile: true, mends);
    }

    /// <summary>Starts an act towards <paramref name="toward"/>, a direction of any length, with what the hand holds.</summary>
    public void BeginAimed(PlayerAct act, Vector2 toward, bool onTile = false, bool mends = false)
    {
        if (act == PlayerAct.None)
        {
            return;
        }

        ItemSlot held = this.HeldSlot();
        _ = _items.Rules.Items.TryGet(held.ItemId, out ItemArchetype? item);
        this.Pose(ActionAnimationRules.KindOf(act, item), held.ItemId, toward, onTile: onTile, mends: mends);
    }

    /// <summary>Poses the hero for a skill of <paramref name="kind"/>, with what the hand holds.</summary>
    public void PoseHeld(ActionAnimationKind kind, Vector2 toward, float impactDistance) =>
        this.Pose(kind, this.HeldSlot().ItemId, toward, impactDistance);

    private ItemSlot HeldSlot()
    {
        lock (_world.Gate)
        {
            return _bag.Container.GetSlot(_bag.SelectedSlot);
        }
    }

    /// <summary>Poses the hero for an action of <paramref name="kind"/> towards <paramref name="toward"/>.</summary>
    public void Pose(ActionAnimationKind kind, uint heldItemId, Vector2 toward, float impactDistance = 0f, bool onTile = false, bool mends = false)
    {
        Vector2 aim = toward.LengthSquared() > 1e-4f ? Vector2.Normalize(toward) : _action.Facing;
        _action.Begin(kind, aim, heldItemId, impactDistance, onTile, mends);
    }
}

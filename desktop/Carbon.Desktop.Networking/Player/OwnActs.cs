// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Entities;
using Carbon.Contracts.Maps;
using Carbon.Desktop.Abstractions.Configuration.Synced;
using Carbon.Desktop.Abstractions.World.Combat;
using Carbon.Desktop.Networking.Session;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using Carbon.Maps.Building.Structures;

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
    private readonly InventorySession _inventory;
    private readonly SyncedItemCatalog _items;
    private readonly SyncedFoodCatalog _foods;

    /// <summary>Initializes the acts.</summary>
    public OwnActs(
        ReplicatedWorld world,
        LocalAvatar avatar,
        LocalActionState action,
        InventorySession inventory,
        SyncedItemCatalog items,
        SyncedFoodCatalog foods)
    {
        _world = world ?? throw new ArgumentNullException(nameof(world));
        _avatar = avatar ?? throw new ArgumentNullException(nameof(avatar));
        _action = action ?? throw new ArgumentNullException(nameof(action));
        _inventory = inventory ?? throw new ArgumentNullException(nameof(inventory));
        _items = items ?? throw new ArgumentNullException(nameof(items));
        _foods = foods ?? throw new ArgumentNullException(nameof(foods));
    }

    /// <summary>
    /// Poses the hero for the primary action with <paramref name="held"/> in the hand, towards where they aim. A shot is
    /// posed as its cast is for everybody else, and a use that is no act (a scroll, a map, a horn) by the own hero alone.
    /// </summary>
    public void BeginPrimaryAction(ItemArchetype? held, uint heldItemId)
    {
        if (held is { Category: ItemCategory.Weapon, ProjectileSpeed: > 0f })
        {
            this.Pose(ActionAnimationRules.ResolveActionKind(held), heldItemId, _action.AimDirection);
            return;
        }

        PlayerAct act = this.OfPrimaryAction(held);
        if (act == PlayerAct.None)
        {
            this.Pose(ActionAnimationKind.ConsumeItem, heldItemId, _action.AimDirection);
            return;
        }

        this.BeginAimed(act, _action.AimDirection);
    }

    /// <summary>
    /// Gets the act of the primary action with <paramref name="held"/> in the hand: a meal, a drink, a thing put down, or
    /// else a swing. A consumable that is neither eaten nor drunk is no act.
    /// </summary>
    public PlayerAct OfPrimaryAction(ItemArchetype? held)
    {
        if (held is null)
        {
            return PlayerAct.Swing;
        }

        if (held.Category == ItemCategory.Consumable)
        {
            if (_foods.TryGet(_items, held.Id, out _))
            {
                return PlayerAct.Eat;
            }

            if (_items.Rules.ItemCatalog.TryGet(held.Id, out ItemCatalogEntry? entry) && ConsumableRules.IsDrink(entry))
            {
                return PlayerAct.Drink;
            }

            return held.HealHealth > 0f ? PlayerAct.Eat : PlayerAct.None;
        }

        if (held.Category != ItemCategory.Placeable)
        {
            return PlayerAct.Swing;
        }

        // A sapling is the one thing put down from the hand that is no structure.
        StructureKind structure = (StructureKind)held.PlaceableStructureType;
        return structure == StructureKind.None ? PlayerAct.Sow : OfStructure(structure);
    }

    /// <summary>Gets what putting <paramref name="structure"/> down is: a farm plot is tilled, anything else hammered.</summary>
    public static PlayerAct OfStructure(StructureKind structure) =>
        structure == StructureKind.FarmPlot ? PlayerAct.Till : PlayerAct.Hammer;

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
    public void Begin(PlayerAct act) => this.BeginAimed(act, _action.Facing);

    /// <summary>Starts an act on a tile.</summary>
    public void BeginAtTile(PlayerAct act, int tileX, int tileY)
    {
        float size = _avatar.TileSize;
        this.BeginAimed(act, new Vector2((tileX + 0.5f) * size, (tileY + 0.5f) * size) - _avatar.Position);
    }

    /// <summary>Starts an act towards <paramref name="toward"/>, a direction of any length, with what the hand holds.</summary>
    public void BeginAimed(PlayerAct act, Vector2 toward)
    {
        if (act == PlayerAct.None)
        {
            return;
        }

        ItemSlot held;
        lock (_world.Gate)
        {
            held = _inventory.Container.GetSlot(_inventory.SelectedSlot);
        }

        _ = _items.Rules.Items.TryGet(held.ItemId, out ItemArchetype? item);
        this.Pose(ActionAnimationRules.KindOf(act, item), held.ItemId, toward);
    }

    /// <summary>Poses the hero for an action of <paramref name="kind"/> towards <paramref name="toward"/>.</summary>
    public void Pose(ActionAnimationKind kind, uint heldItemId, Vector2 toward, float impactDistance = 0f)
    {
        Vector2 aim = toward.LengthSquared() > 1e-4f ? Vector2.Normalize(toward) : _action.Facing;
        _action.AimDirection = aim;
        _action.Facing = aim;

        byte comboStep = _action.NextComboStep(kind);
        float seconds = ActionDurations.Seconds(kind, comboStep);
        _action.Action = new ActionState(kind, seconds, seconds, aim, heldItemId, comboStep, impactDistance);
        if (HeroAttackTiming.StyleOf(kind, comboStep) != HeroAttackStyle.None || kind == ActionAnimationKind.SpinSlash)
        {
            _action.SwingTimer = seconds;
        }
    }
}

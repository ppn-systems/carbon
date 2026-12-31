// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Data.Registry;
using Carbon.Desktop.Abstractions.Catalogs;
using Carbon.Desktop.Abstractions.Configuration.Synced;
using Carbon.Desktop.Abstractions.Hud;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Networking.Core;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using Carbon.Progression.Characters;
using Carbon.Progression.Skills;

namespace Carbon.Desktop.Networking.Player.Inventory;

/// <summary>The item in the hand, why it cannot be used now, and the wait after a potion.</summary>
internal sealed class HeldItemRules
{
    private readonly ReplicatedWorld _world;
    private readonly LocalPlayerState _local;
    private readonly InventoryBag _bag;
    private readonly SyncedItemCatalog _items;
    private readonly SyncedFoodCatalog _foods;
    private readonly SyncedSkillCatalog _skills;
    private readonly SessionFeedback _feedback;

    /// <summary>Initializes the rules.</summary>
    public HeldItemRules(
        ReplicatedWorld world,
        LocalPlayerState local,
        InventoryBag bag,
        SyncedItemCatalog items,
        SyncedFoodCatalog foods,
        SyncedSkillCatalog skills,
        SessionFeedback feedback)
    {
        _world = world ?? throw new ArgumentNullException(nameof(world));
        _local = local ?? throw new ArgumentNullException(nameof(local));
        _bag = bag ?? throw new ArgumentNullException(nameof(bag));
        _items = items ?? throw new ArgumentNullException(nameof(items));
        _foods = foods ?? throw new ArgumentNullException(nameof(foods));
        _skills = skills ?? throw new ArgumentNullException(nameof(skills));
        _feedback = feedback ?? throw new ArgumentNullException(nameof(feedback));
    }

    /// <summary>Gets what the selected hotbar slot holds.</summary>
    public HeldItem Read()
    {
        lock (_world.Gate)
        {
            byte slot = _bag.SelectedSlot;
            ItemSlot stack = _bag.Container.GetSlot(slot);
            ItemArchetype? item = null;
            if (stack.ItemId > 0 && _items.Rules.Items.TryGet(stack.ItemId, out ItemArchetype? known))
            {
                item = known;
            }

            return new HeldItem(slot, stack, item);
        }
    }

    /// <summary>Gets whether the hand is still busy with an act or a cast.</summary>
    public bool IsActionLocked
    {
        get
        {
            lock (_world.Gate)
            {
                return _local.Waits.IsLocked;
            }
        }
    }

    /// <summary>
    /// Gets whether <paramref name="held"/> waits for the potion cooldown. A click during the wait is ignored by the
    /// server, so nothing is played or sent.
    /// </summary>
    public bool IsCooling(in HeldItem held)
    {
        lock (_world.Gate)
        {
            return _local.Waits.Cooldowns.GetValueOrDefault(ItemUseRules.PotionWaitId) > 0f &&
                ItemUseRules.WaitsForPotionCooldown(_items, _foods, held.Stack.ItemId);
        }
    }

    /// <summary>Refuses, with the notice, an elixir that would reset nothing.</summary>
    public bool RefuseIdleRespec(ItemArchetype item)
    {
        ArgumentNullException.ThrowIfNull(item);
        if (!item.ResetsAttributes)
        {
            return false;
        }

        lock (_world.Gate)
        {
            if (_local.Growth.Progression.GetTotalSpentAttributePoints() > 0)
            {
                return false;
            }
        }

        _feedback.Notify(HudNotice.Warning(GameText.Get("character.respec_nothing_to_reset")));
        return true;
    }

    /// <summary>Refuses, with the notice, a shot of <paramref name="item"/> that costs more than the mana left.</summary>
    public bool RefuseShortOfMana(ItemArchetype? item)
    {
        if (item is null)
        {
            return false;
        }

        lock (_world.Gate)
        {
            if (!IsShortOfMana(item, _skills.Current, _local.Growth.Progression, _local.Vitals.Mana))
            {
                return false;
            }
        }

        _feedback.Notify(HudNotice.Warning(GameText.Get("hud.not_enough_mana")));
        return true;
    }

    /// <summary>
    /// Returns whether a shot of <paramref name="weapon"/> costs more than <paramref name="mana"/> with the mastery the
    /// server told, as the server charges it.
    /// </summary>
    public static bool IsShortOfMana(
        ItemArchetype weapon,
        DefinitionRegistry<ushort, SkillDefinition> skills,
        CharacterProgressionState progression,
        float mana) =>
        weapon is { ProjectileSpeed: > 0f, AttackManaCost: > 0f } &&
        mana < SkillMasteryPolicy.EvaluateRanged(weapon, skills, progression).ShotManaCost(weapon.AttackManaCost);

    /// <summary>
    /// Starts the wait after using <paramref name="item"/>, if it has one. It starts with the send: the server's word of
    /// it comes only with the next stats.
    /// </summary>
    public void StartWait(ItemArchetype? item)
    {
        float wait = item is null ? 0f : ItemUseRules.WaitAfter(_items, _foods, item.Id);
        if (wait > 0f)
        {
            lock (_world.Gate)
            {
                _local.Waits.Cooldowns[ItemUseRules.PotionWaitId] = wait;
            }
        }
    }
}

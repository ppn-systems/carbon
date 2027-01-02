// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.App.Abstractions.Catalogs;
using Carbon.App.Abstractions.Events;
using Carbon.App.Abstractions.Hud;
using Carbon.App.Abstractions.Localization;
using Carbon.App.Networking.Core;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using Carbon.Survival.Food;

namespace Carbon.App.Networking.Player.Inventory;

/// <summary>
/// Announces what the player really gained. It counts what is carried by item and forge level, waits until the pushes of
/// one server action have settled (a steady stream is cut at a short gap), and reports only a net change: moving, equipping, splitting and swapping add nothing.
/// Food that turned into its spoiled item is a warning, and a level a forge reply reported as moved is no gain (the reply tells it). The caller holds the world lock.
/// </summary>
/// <param name="bag">The bag that is counted.</param>
/// <param name="items">The item names.</param>
/// <param name="foods">What spoils into what.</param>
/// <param name="position">Gets where the player stands, under the world lock: the numbers float over them.</param>
/// <param name="feedback">Where the news goes.</param>
internal sealed class InventoryGainTracker(
    InventoryBag bag,
    SyncedItemCatalog items,
    SyncedFoodCatalog foods,
    Func<Vector2> position,
    SessionFeedback feedback)
{
    /// <summary>Seconds without a count change before the difference is announced.</summary>
    internal const float QuietSeconds = 0.25f;

    /// <summary>In a stream of changes, seconds after which the next short gap announces what arrived.</summary>
    internal const float BusySeconds = 1.25f;

    /// <summary>The gap that ends the pushes of one server action inside a stream.</summary>
    internal const float GapSeconds = 0.05f;

    /// <summary>Seconds after which a stream without any gap is announced anyway.</summary>
    internal const float MaxWaitSeconds = 1.5f;

    private readonly InventoryBag _bag = bag ?? throw new ArgumentNullException(nameof(bag));
    private readonly SyncedItemCatalog _items = items ?? throw new ArgumentNullException(nameof(items));
    private readonly SyncedFoodCatalog _foods = foods ?? throw new ArgumentNullException(nameof(foods));
    private readonly Func<Vector2> _position = position ?? throw new ArgumentNullException(nameof(position));
    private readonly SessionFeedback _feedback = feedback ?? throw new ArgumentNullException(nameof(feedback));
    private Dictionary<(uint ItemId, byte Level), int> _baseline = new(64);
    private Dictionary<(uint ItemId, byte Level), int> _current = new(64);
    private readonly Dictionary<(uint ItemId, byte Level), int> _delta = new(64);
    private readonly List<(uint ItemId, byte Level)> _keys = new(64);
    private readonly List<(uint ItemId, byte From, byte To)> _forged = new(4);
    private readonly List<(uint ItemId, int Count)> _revealed = new(8);
    private float _quiet;
    private float _waited;

    /// <summary>Gets whether a change is waiting to be announced.</summary>
    public bool Pending { get; private set; }

    /// <summary>Takes what is in the bag as already known, so nothing in it is news: its arrival has changed.</summary>
    public void RebaseLocked()
    {
        Count(_bag.Container, _baseline);
        _forged.Clear();
        _revealed.Clear();
        this.Pending = false;
    }

    /// <summary>Restarts the quiet window after a slot's item, forge level or quantity changed.</summary>
    public void TouchLocked()
    {
        if (!this.Pending)
        {
            _waited = 0f;
        }

        this.Pending = true;
        _quiet = QuietSeconds;
    }

    /// <summary>
    /// Takes a forge reply that moved <paramref name="itemId"/> from <paramref name="from"/> to <paramref name="to"/>, so
    /// the piece is not counted as gained. Without it a level change is an ordinary trade.
    /// </summary>
    public void NoteForgeLocked(uint itemId, byte from, byte to)
    {
        if (from != to)
        {
            _forged.Add((itemId, from, to));
        }
    }

    /// <summary>
    /// Takes that <paramref name="count"/> of <paramref name="itemId"/> came out of a bag, so they are not announced: the
    /// screen that pictures the opening tells them.
    /// </summary>
    public void NoteRevealedLocked(uint itemId, int count) => _revealed.Add((itemId, count));

    /// <summary>Advances the quiet window and announces the net change when it ends.</summary>
    public void StepLocked(float dt)
    {
        if (!this.Pending)
        {
            return;
        }

        _quiet -= dt;
        _waited += dt;
        bool gapInAStream = _waited >= BusySeconds && QuietSeconds - _quiet >= GapSeconds;
        if (_quiet > 0f && !gapInAStream && _waited < MaxWaitSeconds)
        {
            return;
        }

        this.Pending = false;
        Count(_bag.Container, _current);
        this.CollectDelta();
        this.AnnounceSpoiled();
        Vector2 playerPosition = _position();
        this.SettleForged();
        this.SettleRevealed();
        for (int i = 0; i < _keys.Count; i++)
        {
            int gained = _delta[_keys[i]];
            if (gained > 0)
            {
                string popup = $"+{GameText.Numbers.Quantity(gained)} {_items.GetDisplayName(_keys[i].ItemId)}";
                _feedback.Combat.Add(new CombatFeedbackEvent(playerPosition + new Vector2(0f, -12f), gained, IsCritical: false, IsHeal: true, Label: popup));
                _feedback.Notices.Add(HudNotice.Success(popup));
            }
        }

        (_baseline, _current) = (_current, _baseline);
    }

    // What a bag gave is told by the screen that opened, not by a notice (ADR-230 D7).
    private void SettleRevealed()
    {
        for (int i = 0; i < _revealed.Count; i++)
        {
            (uint itemId, int count) = _revealed[i];
            if (_delta.TryGetValue((itemId, 0), out int gained) && gained > 0)
            {
                _delta[(itemId, 0)] = Math.Max(0, gained - count);
            }
        }

        _revealed.Clear();
    }

    private static void Count(InventoryContainer inventory, Dictionary<(uint ItemId, byte Level), int> totals)
    {
        totals.Clear();
        for (int i = 0; i < inventory.Capacity; i++)
        {
            ItemSlot slot = inventory.GetSlot(i);
            if (!slot.IsEmpty && slot.Quantity > 0)
            {
                (uint, byte) key = (slot.ItemId, slot.UpgradeLevel);
                totals[key] = totals.GetValueOrDefault(key) + slot.Quantity;
            }
        }
    }

    private void CollectDelta()
    {
        _delta.Clear();
        _keys.Clear();
        foreach (KeyValuePair<(uint ItemId, byte Level), int> now in _current)
        {
            _delta[now.Key] = now.Value - _baseline.GetValueOrDefault(now.Key);
            _keys.Add(now.Key);
        }

        foreach (KeyValuePair<(uint ItemId, byte Level), int> before in _baseline)
        {
            if (!_current.ContainsKey(before.Key))
            {
                _delta[before.Key] = -before.Value;
                _keys.Add(before.Key);
            }
        }
    }

    // A food that went down while its spoiled item went up spoiled; neither side is a gain.
    private void AnnounceSpoiled()
    {
        for (int i = 0; i < _keys.Count; i++)
        {
            (uint ItemId, byte Level) food = _keys[i];
            if (_delta[food] >= 0 || !_foods.TryGet(_items, food.ItemId, out FoodDefinition? definition) || definition.SpoilsInto.Length == 0)
            {
                continue;
            }

            for (int j = 0; j < _keys.Count; j++)
            {
                (uint ItemId, byte Level) spoiled = _keys[j];
                if (_delta[spoiled] > 0 && _items.TryGet(spoiled.ItemId, out ItemCatalogEntry? entry) && string.Equals(entry.Code, definition.SpoilsInto, StringComparison.Ordinal))
                {
                    int count = Math.Min(-_delta[food], _delta[spoiled]);
                    _delta[food] += count;
                    _delta[spoiled] -= count;
                    _feedback.Notices.Add(HudNotice.Warning(GameText.Format("inventory.spoiled", new TextArg("item", _items.GetDisplayName(food.ItemId)))));
                    break;
                }
            }
        }
    }

    // A level change the forge reply reported is the same piece: neither side is a gain.
    private void SettleForged()
    {
        for (int i = 0; i < _forged.Count; i++)
        {
            (uint itemId, byte from, byte to) = _forged[i];
            if (_delta.GetValueOrDefault((itemId, from)) >= 0 || _delta.GetValueOrDefault((itemId, to)) <= 0)
            {
                continue;
            }

            _delta[(itemId, from)]++;
            _delta[(itemId, to)]--;
        }

        _forged.Clear();
    }
}

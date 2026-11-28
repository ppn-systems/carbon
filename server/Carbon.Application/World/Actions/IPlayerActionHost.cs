// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Application.World.Players;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;

namespace Carbon.Application.World.Actions;

/// <summary>World-side effects of a player action that belong to other parts of the world.</summary>
internal interface IPlayerActionHost
{
    /// <summary>Flags the character for saving.</summary>
    void MarkCharacterDirty(PlayerState state, bool inventoryChanged);

    /// <summary>Stands a resting player up.</summary>
    void Wake(PlayerState state);

    /// <summary>Starts a meal when the active slot holds food; returns whether the item was handled as food.</summary>
    bool TryBeginEating(PlayerState state, in ItemSlot activeSlot);

    /// <summary>Uses a placeable kit (places its blueprint).</summary>
    void UsePlaceable(PlayerState state, Vector2 attackerPos, ItemSlot activeSlot, ItemArchetype archetype);

    /// <summary>Recomputes the player's derived stats from level, gear and progression.</summary>
    void RecomputeDerivedStats(PlayerState state);

    /// <summary>Broadcasts the player's visible armor and held weapon to nearby players (after an item broke, ADR-035).</summary>
    void BroadcastEquipment(PlayerState state);
}

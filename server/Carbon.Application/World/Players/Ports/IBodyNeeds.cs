// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Abstractions.Persistence.Identity;
using Carbon.Abstractions.World.Snapshots.Player;
using Carbon.Contracts.Entities.Vitals;
using Carbon.Simulation.ECS;
using Carbon.Survival.Components;
using Carbon.Survival.Config;

namespace Carbon.Application.World.Players.Ports;

/// <summary>A body's hunger, thirst and fatigue, as a player's life reads and resets them.</summary>
internal interface IBodyNeeds
{
    /// <summary>Gets the tuning in effect.</summary>
    NeedsConfig Config { get; }

    /// <summary>Gets whether the needs stop health coming back.</summary>
    bool IsHealthRegenBlocked(Entity entity);

    /// <summary>Gets the factor the needs put on movement.</summary>
    float GetMoveScale(Entity entity);

    /// <summary>Gets what the entity's needs show the client.</summary>
    PlayerNeedsSnapshot BuildSnapshot(Entity entity, RestMode restMode);

    /// <summary>Gets the needs a stored character comes back with.</summary>
    NeedsComponent Restore(CharacterRecord character);

    /// <summary>Puts the needs back after a death.</summary>
    void ResetAfterDeath(Entity entity);

    /// <summary>Gets whether the item is food, and its code.</summary>
    bool TryGetFoodCode(uint itemId, out string code);
}

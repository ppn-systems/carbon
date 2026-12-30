// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Survival.Events;

namespace Carbon.Application.World.Players.Ports;

/// <summary>A player's meal, as the world interrupts it. Call under the world lock.</summary>
internal interface IMealStop
{
    /// <summary>Stops the meal if the food has left its slot.</summary>
    void StopIfFoodMovedLocked(PlayerState state);

    /// <summary>Stops the meal for the reason.</summary>
    void StopLocked(PlayerState state, MealInterruptReason reason);
}

// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Survival.Stamina;

namespace Carbon.Application.World.Players.Ports;

/// <summary>The player's stamina, as the movement step spends it and their own report sends it. Call under the world lock.</summary>
internal interface IStaminaPool
{
    /// <summary>Advances the stamina by one tick.</summary>
    StaminaTickOutcome StepTick(PlayerState state, float deltaSeconds, bool wantsSprint, bool isSwimming, bool isMoving, float effectScale = 1f);

    /// <summary>Queues the stamina status if it changed since it was last sent.</summary>
    void QueueStatusIfChanged(PlayerState state);
}

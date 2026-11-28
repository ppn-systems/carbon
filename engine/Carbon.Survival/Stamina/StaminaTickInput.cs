// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Survival.Components;

namespace Carbon.Survival.Stamina;

/// <summary>
/// Per-tick inputs for <see cref="StaminaTick.Step"/> (shared by authoritative server simulation and client prediction).
/// </summary>
public readonly record struct StaminaTickInput(
    float DeltaSeconds,
    float MaxStamina,
    bool WantsSprint,
    bool IsSwimming,
    bool IsMoving,
    bool IsResting,
    RestState Fatigue,
    HungerState Hunger,
    float StatusRegenMultiplier = 1f,
    bool IsDead = false);

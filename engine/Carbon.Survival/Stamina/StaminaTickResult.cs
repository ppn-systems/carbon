// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Survival.Stamina;

/// <summary>
/// Outcome of one <see cref="StaminaTick.Step"/> evaluation.
/// </summary>
public readonly record struct StaminaTickResult(
    bool IsSprinting,
    bool IsSwimStroking,
    bool Drained);

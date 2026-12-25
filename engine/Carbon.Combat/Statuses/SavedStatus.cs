// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Combat.Statuses.Config;

namespace Carbon.Combat.Statuses;

/// <summary>One entry of the saved text of status effects, resolved against the definitions.</summary>
/// <param name="Definition">The effect.</param>
/// <param name="RemainingMs">What is left of it, never 0.</param>
/// <param name="Stacks">Stack count.</param>
/// <param name="Level">Effect level.</param>
public readonly record struct SavedStatus(StatusEffectDefinition Definition, uint RemainingMs, byte Stacks, byte Level);

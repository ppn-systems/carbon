// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.AI.States;
using Carbon.AI.Systems;
using Carbon.Combat.Attacks;
using Carbon.Combat.Statuses.Config;

namespace Carbon.Creatures;

/// <summary>What the host gives the creature systems to act through.</summary>
/// <param name="Effects">Host attack side effects.</param>
/// <param name="Ai">Optional factory of the AI system (e.g. with a walkability grid), given the creatures' body.</param>
/// <param name="StatusCatalog">Optional status effect catalog provider used to apply behavior effects (e.g. flee buff).</param>
public readonly record struct CreatureHooks(
    IAttackEffects Effects,
    Func<IAiBody, AiBehaviorSystem>? Ai = null,
    Func<StatusEffectCatalog>? StatusCatalog = null);

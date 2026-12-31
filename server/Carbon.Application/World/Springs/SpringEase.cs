// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Core.Combat;
using Carbon.Application.World.Needs;
using Carbon.Application.World.Players;
using Carbon.Application.World.StatusEffects;
using Carbon.Combat.Statuses;

namespace Carbon.Application.World.Springs;

/// <summary>What a finished soak gives (ADR-213 D3): full rest, no frostbite and the spring's warmth.</summary>
internal sealed class SpringEase(NeedsService needs, StatusEffectService statusEffects)
{
    /// <summary>The effect a soak gives.</summary>
    public const string Warmth = "thermal_ease";

    /// <summary>Gives it to the bather; call under the world lock.</summary>
    public void GiveLocked(PlayerState state)
    {
        needs.FillRest(state.Entity);
        _ = statusEffects.RemoveByKey(state.Entity, StatusEffectKeys.Frostbite);
        _ = statusEffects.Apply(state.Entity, Warmth, StatusSource.Spring);
        state.IsStatsDirty = true;
    }
}

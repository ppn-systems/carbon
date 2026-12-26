// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Entities;

namespace Carbon.Desktop.Rendering.World.Actors;

/// <summary>How far each sign on one body stands, from 0 (none) to 1 (whole).</summary>
internal readonly record struct SignLevels(float Frost, float Burning, float Poisoned, float Bleeding, float Stunned)
{
    /// <summary>Gets the effects that show anything.</summary>
    public ActorVisualEffectMask Shown =>
        (this.Frost > 0f ? ActorVisualEffectMask.Frostbite : 0)
        | (this.Burning > 0f ? ActorVisualEffectMask.Burning : 0)
        | (this.Poisoned > 0f ? ActorVisualEffectMask.Poisoned : 0)
        | (this.Bleeding > 0f ? ActorVisualEffectMask.Bleeding : 0)
        | (this.Stunned > 0f ? ActorVisualEffectMask.Stunned : 0);

    /// <summary>Gets the signs of <paramref name="effects"/>, each whole.</summary>
    public static SignLevels Whole(ActorVisualEffectMask effects) => new(
        Level(effects, ActorVisualEffectMask.Frostbite),
        Level(effects, ActorVisualEffectMask.Burning),
        Level(effects, ActorVisualEffectMask.Poisoned),
        Level(effects, ActorVisualEffectMask.Bleeding),
        Level(effects, ActorVisualEffectMask.Stunned));

    private static float Level(ActorVisualEffectMask effects, ActorVisualEffectMask one) => (effects & one) != 0 ? 1f : 0f;
}

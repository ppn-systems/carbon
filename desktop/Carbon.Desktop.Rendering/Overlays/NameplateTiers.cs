// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Entities;
using Carbon.Desktop.Abstractions.World;

namespace Carbon.Desktop.Rendering.Overlays;

/// <summary>Chooses the tier of an actor's plate.</summary>
internal static class NameplateTiers
{
    /// <summary>Gets the tier of <paramref name="actor"/>.</summary>
    /// <param name="actor">The actor.</param>
    /// <param name="isTarget">Whether it is targeted, hovered or locked.</param>
    /// <param name="isAttacking">Whether it attacked a moment ago.</param>
    public static NameplateTier Of(in RemoteEntityView actor, bool isTarget, bool isAttacking)
    {
        if (actor.Kind != EntityKind.Monster)
        {
            return NameplateTier.Tag;
        }

        if (isTarget)
        {
            return NameplateTier.Full;
        }

        if (actor.Rank >= MonsterRank.Elite || isAttacking)
        {
            return NameplateTier.Named;
        }

        if (IsHurt(in actor))
        {
            return actor.Rank == MonsterRank.Normal ? NameplateTier.SmallBar : NameplateTier.Named;
        }

        return NameplateTier.Pip;
    }

    /// <summary>Gets whether the actor has lost health.</summary>
    public static bool IsHurt(in RemoteEntityView actor) => actor.MaxHealth > 0f && actor.CurrentHealth < actor.MaxHealth - 0.5f;
}

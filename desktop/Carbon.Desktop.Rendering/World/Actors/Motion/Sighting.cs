// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Numerics;
using Carbon.Contracts.Entities.Presence;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Abstractions.World.Views;

namespace Carbon.Desktop.Rendering.World.Actors.Motion;

/// <summary>What is seen of a monster that its mood is read from (ADR-179 D6); the server sends no mood.</summary>
/// <param name="ToPlayer">From it to the nearest living player, or <see langword="null"/> when there is none.</param>
/// <param name="HealthShare">Its health as a share of the whole.</param>
/// <param name="Boss">Whether it is a boss.</param>
/// <param name="Striking">Whether it attacks.</param>
internal readonly record struct Sighting(Vector2? ToPlayer, float HealthShare, bool Boss, bool Striking)
{
    /// <summary>Gets what is seen of <paramref name="figure"/>, or <see langword="null"/> for what is no living monster.</summary>
    public static Sighting? Of(IWorldCombatView combat, IWorldTerrainView terrain, in RemoteEntityView figure)
    {
        if (figure.Kind != EntityKind.Monster || (figure.MaxHealth > 0f && figure.CurrentHealth <= 0f))
        {
            return null;
        }

        Vector2? nearest = null;
        if (combat.LocalPlayerHealth > 0f)
        {
            nearest = terrain.LocalPlayerInterpolatedPosition - figure.Position;
        }

        IReadOnlyList<RemoteEntityView> others = terrain.RemoteEntities;
        for (int i = 0; i < others.Count; i++)
        {
            RemoteEntityView other = others[i];
            if (other.Kind == EntityKind.Player && !RemoteActorPresenter.IsDead(in other))
            {
                Vector2 to = other.Position - figure.Position;
                if (nearest is not { } best || to.LengthSquared() < best.LengthSquared())
                {
                    nearest = to;
                }
            }
        }

        float share = figure.MaxHealth > 0f ? figure.CurrentHealth / figure.MaxHealth : 1f;
        return new Sighting(
            nearest, share, figure.Rank == MonsterRank.Boss, figure.Attack.IsActive || figure.AttackAnimRemaining > 0f);
    }
}

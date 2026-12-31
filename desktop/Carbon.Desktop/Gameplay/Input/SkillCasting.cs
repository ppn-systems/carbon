// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Contracts.Entities.Presence;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Abstractions.World.Views;
using Carbon.Progression.Characters;

namespace Carbon.Desktop.Gameplay.Input;

/// <summary>Casting a skill: from its key at the cursor, from the skill bar at the best target.</summary>
internal sealed class SkillCasting(IWorldCombatView combat, IWorldTerrainView terrain, IHeroRequests hero)
{
    /// <summary>Farthest monster the skill bar aims at by itself, in world pixels.</summary>
    private const float SmartAimRadius = 250f;

    /// <summary>How far ahead of the player the skill bar aims with no monster in that radius.</summary>
    private const float AheadPixels = 96f;

    private Vector2 _lastMoveDirection = Vector2.UnitX;

    /// <summary>Remembers the last walking direction, which the skill bar aims along.</summary>
    /// <param name="move">This frame's movement input.</param>
    public void TrackMoveDirection(Vector2 move)
    {
        if (move.LengthSquared() > 1e-4f)
        {
            _lastMoveDirection = Vector2.Normalize(move);
        }
    }

    /// <summary>Casts the skill equipped in <paramref name="slot"/> at <paramref name="aim"/>.</summary>
    public void CastSlot(byte slot, Vector2 aim)
    {
        Span<ushort> equipped = stackalloc ushort[CharacterProgressionState.MaxEquippedSkillSlots];
        combat.Growth.CopyEquippedSkillSlots(equipped);
        if (slot < equipped.Length && equipped[slot] != 0)
        {
            _ = hero.TryCastSkill(equipped[slot], aim);
        }
    }

    /// <summary>Casts at the locked target, else at the nearest monster, else ahead of the player.</summary>
    public void CastAtBestTarget(ushort skillId) => _ = hero.TryCastSkill(skillId, this.BestAim());

    private Vector2 BestAim()
    {
        Vector2 player = terrain.LocalPlayerInterpolatedPosition;
        IReadOnlyList<RemoteEntityView> remotes = terrain.RemoteEntities;
        ulong locked = combat.LockedTargetNetworkId;
        if (locked != 0UL)
        {
            for (int i = 0; i < remotes.Count; i++)
            {
                if (remotes[i].NetworkId == locked && remotes[i].CurrentHealth > 0f)
                {
                    return remotes[i].Position;
                }
            }
        }

        float nearest = SmartAimRadius * SmartAimRadius;
        Vector2 aim = player + (_lastMoveDirection * AheadPixels);
        for (int i = 0; i < remotes.Count; i++)
        {
            RemoteEntityView monster = remotes[i];
            if (monster.Kind != EntityKind.Monster || monster.CurrentHealth <= 0f)
            {
                continue;
            }

            float distance = Vector2.DistanceSquared(player, monster.Position);
            if (distance < nearest)
            {
                nearest = distance;
                aim = monster.Position;
            }
        }

        return aim;
    }
}

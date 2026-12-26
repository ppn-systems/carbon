// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Application.World.StatusEffects;
using Carbon.Maps.Props;
using Carbon.Maps.Streaming;

namespace Carbon.Application.World.Caverns;

/// <summary>
/// Zero-allocation evaluator for subterranean floor hazards (<see cref="MapPropKind.FloorSpikeTrap"/> and
/// <see cref="MapPropKind.ToxicSporeVent"/>) with a per-player 30-tick cooldown (ADR-077).
/// </summary>
internal static class CavernHazardService
{
    /// <summary>Minimum simulation ticks between consecutive floor hazard triggers for the same player.</summary>
    public const long CooldownTicks = 30;

    /// <summary>
    /// Checks whether <paramref name="worldPosition"/> overlaps an intact floor trap in <paramref name="world"/>
    /// and advances <paramref name="nextTrapTriggerTick"/> when triggered.
    /// </summary>
    public static CavernHazardKind TryTriggerAtPlayerPosition(
        ChunkWorld2D world,
        Vector2 worldPosition,
        long currentTick,
        ref long nextTrapTriggerTick)
    {
        ArgumentNullException.ThrowIfNull(world);

        if (currentTick < nextTrapTriggerTick)
        {
            return CavernHazardKind.None;
        }

        int tileX = (int)MathF.Floor(worldPosition.X / world.TileSize);
        int tileY = (int)MathF.Floor(worldPosition.Y / world.TileSize);
        if (!world.Props.TryPeekPropAt(tileX, tileY, out MapProp prop) || prop.Destructibility.IsDestroyed)
        {
            return CavernHazardKind.None;
        }

        CavernHazardKind hazard = CavernHazardKind.None;
        if (prop.Type == MapPropKind.FloorSpikeTrap)
        {
            hazard = CavernHazardKind.FloorSpikeTrap;
        }
        else if (prop.Type == MapPropKind.ToxicSporeVent)
        {
            hazard = CavernHazardKind.ToxicSporeVent;
        }

        if (hazard != CavernHazardKind.None)
        {
            nextTrapTriggerTick = currentTick + CooldownTicks;
        }

        return hazard;
    }

    /// <summary>
    /// Evaluates whether <paramref name="worldPosition"/> triggers a floor hazard and returns its damage and status
    /// effect payload.
    /// </summary>
    public static CavernHazardEffect TryTriggerEffectAtPlayerPosition(
        ChunkWorld2D world,
        Vector2 worldPosition,
        long currentTick,
        ref long nextTrapTriggerTick)
    {
        CavernHazardKind kind = TryTriggerAtPlayerPosition(world, worldPosition, currentTick, ref nextTrapTriggerTick);
        return kind switch
        {
            CavernHazardKind.FloorSpikeTrap => new CavernHazardEffect(kind, 18f, StatusEffectKeys.Bleeding, 5f, 1),
            CavernHazardKind.ToxicSporeVent => new CavernHazardEffect(kind, 12f, StatusEffectKeys.Poisoned, 7f, 1),
            CavernHazardKind.None or _ => default,
        };
    }
}

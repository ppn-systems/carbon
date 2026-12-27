// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Maps.Caverns.Kinds;
using Carbon.Maps.Props;
using Carbon.Maps.Streaming;

namespace Carbon.Application.World.Caverns;

/// <summary>
/// Zero-allocation evaluator for the floor traps of the mines, with a per-player 30-tick cooldown (ADR-077). What a trap
/// does comes from <see cref="MineCatalog"/>; its damage is a share of the victim's full health that grows with the tier
/// (ADR-194 D6).
/// </summary>
internal static class CavernHazardService
{
    /// <summary>Minimum simulation ticks between consecutive floor hazard triggers for the same player.</summary>
    public const long CooldownTicks = 30;

    /// <summary>
    /// Checks whether <paramref name="worldPosition"/> overlaps an intact floor trap in <paramref name="world"/> and
    /// advances <paramref name="nextTrapTriggerTick"/> when triggered.
    /// </summary>
    public static CavernHazardEffect TryTriggerEffectAtPlayerPosition(
        ChunkWorld2D world,
        MineCatalog mines,
        Vector2 worldPosition,
        float maxHealth,
        int tier,
        long currentTick,
        ref long nextTrapTriggerTick)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(mines);

        if (currentTick < nextTrapTriggerTick)
        {
            return default;
        }

        int tileX = (int)MathF.Floor(worldPosition.X / world.TileSize);
        int tileY = (int)MathF.Floor(worldPosition.Y / world.TileSize);
        if (!world.Props.TryPeekPropAt(tileX, tileY, out MapProp prop) || prop.Destructibility.IsDestroyed ||
            !mines.TryGetTrap(prop.Type, out MineTrap trap))
        {
            return default;
        }

        nextTrapTriggerTick = currentTick + CooldownTicks;
        return new CavernHazardEffect(
            trap.Prop, maxHealth * mines.TrapDamageShare(tier) * trap.Damage, trap.Status, trap.Seconds, 1);
    }
}

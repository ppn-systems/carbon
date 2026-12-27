// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Contracts.Entities.Attacks;
using Carbon.Contracts.Entities.Attacks.S2C;
using Carbon.Contracts.Entities.Presence;
using Carbon.Desktop.Abstractions.Events;
using Carbon.Desktop.Abstractions.World.Combat;
using Carbon.Desktop.Networking.Replication;

namespace Carbon.Desktop.Networking.Player;

/// <summary>Which effects one phase of an announced attack shows, how large and how long.</summary>
internal static class AttackPhaseEffects
{
    /// <summary>Queues the effects of a phase the attacker has just been told of.</summary>
    public static void Emit(List<WorldVfxEvent> effects, EntityAttackPhaseEvent pkt, RemoteEntityState attacker, ushort tickRate)
    {
        BlowWay way = attacker.Attack.View().Way;
        if (pkt.Phase == AttackPhase.Active && pkt.VisualVfxId != 0 && Enum.IsDefined((VfxClipId)pkt.VisualVfxId))
        {
            // A slam falls where its maker stands; a blow or a shot shows a little ahead of it.
            Vector2 vfxPos = way switch
            {
                BlowWay.Spell or BlowWay.Leap => attacker.Attack.Target,
                BlowWay.Slam => attacker.Motion.Position,
                BlowWay.Swing or BlowWay.Shot => attacker.Motion.Position + (attacker.Attack.Direction * 22f),
                _ => attacker.Motion.Position,
            };
            float rotation = MathF.Atan2(attacker.Attack.Direction.Y, attacker.Attack.Direction.X);
            float vfxScale = pkt.AreaRadius > 1f ? Math.Clamp(pkt.AreaRadius / 46f, 0.85f, 2.5f) : 1.0f;
            effects.Add(new WorldVfxEvent((VfxClipId)pkt.VisualVfxId, vfxPos, rotation, vfxScale));
        }
        else if (pkt.Phase == AttackPhase.Windup &&
                 attacker.Rank >= MonsterRank.Elite &&
                 IsForetold(pkt, way))
        {
            // Both sheets are the caster's: they last as long as the windup and go with it when it dies.
            float windupSecs = pkt.PhaseDurationTicks / (float)Math.Max(1, (int)tickRate);
            float sheetSecs = windupSecs > 0.1f ? windupSecs : 0.65f;
            effects.Add(new WorldVfxEvent(
                VfxClipId.SymbolWarningSmall,
                attacker.Motion.Position + new Vector2(0f, -26f),
                0f,
                0.95f,
                DurationOverrideSeconds: sheetSecs,
                CasterEntityId: pkt.NetworkId));
            float ringScale = pkt.AreaRadius > 1f ? Math.Clamp(pkt.AreaRadius / 48f, 0.75f, 2.0f) : 1.0f;
            effects.Add(new WorldVfxEvent(
                VfxClipId.ChargeUpSmall,
                way == BlowWay.Slam ? attacker.Motion.Position : attacker.Attack.Target,
                0f,
                ringScale,
                DurationOverrideSeconds: sheetSecs,
                CasterEntityId: pkt.NetworkId));
        }
    }

    // A spell and a leap are warned of, and a heavy slam. The wire has no damage: a slam that has a strike sheet of its
    // own is a heavy one, which monsters.json keeps true (ADR-158).
    private static bool IsForetold(EntityAttackPhaseEvent pkt, BlowWay way) =>
        way is BlowWay.Spell or BlowWay.Leap || (way == BlowWay.Slam && pkt.VisualVfxId != 0);
}

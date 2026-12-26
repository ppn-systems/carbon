// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Contracts.Entities;
using Carbon.Contracts.Entities.S2C;
using Carbon.Desktop.Abstractions.Events;
using Carbon.Desktop.Networking.Replication;

namespace Carbon.Desktop.Networking.Player;

/// <summary>Which effects one phase of an announced attack shows, how large and how long.</summary>
internal static class AttackPhaseEffects
{
    /// <summary>Queues the effects of a phase the attacker has just been told of.</summary>
    public static void Emit(List<WorldVfxEvent> effects, EntityAttackPhase pkt, RemoteEntityState attacker, ushort tickRate)
    {
        if (pkt.Phase == AttackPhase.Active && pkt.VisualVfxId != 0 && Enum.IsDefined((VfxClipId)pkt.VisualVfxId))
        {
            Vector2 vfxPos = pkt.AttackKind is AttackKind.Spell or AttackKind.Leap
                ? attacker.Attack.Target
                : attacker.Position + (attacker.Attack.Direction * 22f);
            float rotation = MathF.Atan2(attacker.Attack.Direction.Y, attacker.Attack.Direction.X);
            float vfxScale = pkt.AreaRadius > 1f ? Math.Clamp(pkt.AreaRadius / 46f, 0.85f, 2.5f) : 1.0f;
            effects.Add(new WorldVfxEvent((VfxClipId)pkt.VisualVfxId, vfxPos, rotation, vfxScale));
        }
        else if (pkt.Phase == AttackPhase.Windup &&
                 attacker.Rank >= MonsterRank.Elite &&
                 pkt.AttackKind is AttackKind.Spell or AttackKind.Leap)
        {
            // Both sheets are the caster's: they last as long as the windup and go with it when it dies.
            float windupSecs = pkt.PhaseDurationTicks / (float)Math.Max(1, (int)tickRate);
            float sheetSecs = windupSecs > 0.1f ? windupSecs : 0.65f;
            effects.Add(new WorldVfxEvent(
                VfxClipId.SymbolWarningSmall,
                attacker.Position + new Vector2(0f, -26f),
                0f,
                0.95f,
                DurationOverrideSeconds: sheetSecs,
                CasterEntityId: pkt.NetworkId));
            float ringScale = pkt.AreaRadius > 1f ? Math.Clamp(pkt.AreaRadius / 48f, 0.75f, 2.0f) : 1.0f;
            effects.Add(new WorldVfxEvent(
                VfxClipId.ChargeUpSmall,
                attacker.Attack.Target,
                0f,
                ringScale,
                DurationOverrideSeconds: sheetSecs,
                CasterEntityId: pkt.NetworkId));
        }
    }
}

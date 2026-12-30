// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Contracts.Entities.Attacks;
using Carbon.Desktop.Abstractions.Events;
using Carbon.Progression.Skills;

namespace Carbon.Desktop.Networking.Player.Combat;

/// <summary>
/// The sheets of a skill cast, for the local player's cast and for one somebody else broadcast. Only a ground skill has
/// any: it lands away from its caster, and a sheet on the caster's body would cover the cast's own painter. They are
/// silent, since the cast is heard from the act itself (ADR-057).
/// </summary>
internal static class SkillVfx
{
    /// <summary>
    /// Gets how far from the caster a ground skill lands: at the aim point, no further than the skill reaches. Other skills
    /// have no such point and get 0.
    /// </summary>
    public static float ImpactDistance(Vector2 origin, Vector2 aimTarget, SkillDefinition skillDef, in SkillSpec spec) =>
        skillDef.EffectKind == SkillEffectKind.GroundNova
            ? Math.Clamp(Vector2.Distance(origin, aimTarget), 1f, spec.CastRange > 0f ? spec.CastRange : 200f)
            : 0f;

    /// <summary>Queues the sheets of one cast.</summary>
    public static void Emit(
        List<WorldVfxEvent> effects,
        Vector2 origin,
        Vector2 aimTarget,
        Vector2 aimDir,
        SkillDefinition skillDef,
        in SkillSpec spec)
    {
        if (skillDef.EffectKind != SkillEffectKind.GroundNova || spec.PrimaryVfx == VfxClipId.None)
        {
            return;
        }

        byte tier = spec.VisualTier;
        float tierScale = tier switch
        {
            >= 3 => 1.30f,
            2 => 1.05f,
            _ => 0.78f,
        };
        Vector2 at = origin + (aimDir * ImpactDistance(origin, aimTarget, skillDef, in spec));
        uint primaryTint = tier >= 3
            ? WorldVfxEvent.PackRgba(255, 248, 220, 255)
            : WorldVfxEvent.ColorWhite;

        effects.Add(new WorldVfxEvent(spec.PrimaryVfx, at, Scale: tierScale, TintRgba: primaryTint, Silent: true));
        if (spec.AccentVfx != VfxClipId.None)
        {
            effects.Add(new WorldVfxEvent(spec.AccentVfx, at, Scale: tierScale * 1.1f, DelaySeconds: 0.11f, Silent: true));
        }
    }
}

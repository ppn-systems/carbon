// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Contracts.Entities;
using Carbon.Desktop.Abstractions.Events;
using Carbon.Progression.Skills;

namespace Carbon.Desktop.Networking.Player;

/// <summary>The effects a skill cast shows, for the local player's cast and for one somebody else broadcast.</summary>
internal static class SkillVfx
{
    /// <summary>Queues the effects of one cast.</summary>
    public static void Emit(
        List<WorldVfxEvent> effects,
        Vector2 origin,
        Vector2 aimTarget,
        Vector2 aimDir,
        SkillDefinition skillDef,
        in SkillSpec spec,
        ulong followEntityId,
        bool followLocal)
    {
        if (spec.PrimaryVfx == VfxClipId.None)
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

        float rotation = skillDef.EffectKind is SkillEffectKind.ArcStrike or SkillEffectKind.ProjectileVolley or SkillEffectKind.DashStrike
            ? MathF.Atan2(aimDir.Y, aimDir.X)
            : 0f;
        if (skillDef.Id == SkillCatalog.WhirlwindId)
        {
            rotation = 0f;
        }

        Vector2 vfxPos = origin + new Vector2(0f, -8f);
        if (skillDef.EffectKind == SkillEffectKind.GroundNova)
        {
            float aimDist = Vector2.Distance(origin, aimTarget);
            float clamped = MathF.Min(aimDist, spec.CastRange > 0f ? spec.CastRange : 200f);
            vfxPos = origin + (aimDir * clamped);
        }
        else if (skillDef.EffectKind == SkillEffectKind.DashStrike)
        {
            float dash = spec.CastRange > 0f ? spec.CastRange : 72f;
            effects.Add(new WorldVfxEvent(VfxClipId.WarpDashLarge, vfxPos, rotation, tierScale * 0.75f, DelaySeconds: 0f));
            vfxPos += aimDir * dash;
        }

        bool follow = skillDef.EffectKind is SkillEffectKind.SelfRestore or SkillEffectKind.SelfBuff;
        uint primaryTint = tier >= 3
            ? WorldVfxEvent.PackRgba(255, 248, 220, 255)
            : WorldVfxEvent.ColorWhite;

        effects.Add(new WorldVfxEvent(
            spec.PrimaryVfx,
            vfxPos,
            rotation,
            tierScale,
            primaryTint,
            FollowEntityId: follow && !followLocal ? followEntityId : 0UL,
            FollowLocalPlayer: follow && followLocal));

        if (tier >= 2 && skillDef.EffectKind is SkillEffectKind.GroundNova or SkillEffectKind.ArcStrike && skillDef.Id != SkillCatalog.WhirlwindId)
        {
            effects.Add(new WorldVfxEvent(
                VfxClipId.ChargeUpSmall,
                origin + new Vector2(0f, -8f),
                0f,
                tier >= 3 ? 1.1f : 0.85f,
                FollowEntityId: followLocal ? 0UL : followEntityId,
                FollowLocalPlayer: followLocal));
        }

        if (spec.AccentVfx != VfxClipId.None)
        {
            effects.Add(new WorldVfxEvent(
                spec.AccentVfx,
                vfxPos,
                rotation,
                tierScale * 1.1f,
                DelaySeconds: 0.11f,
                FollowEntityId: follow && !followLocal ? followEntityId : 0UL,
                FollowLocalPlayer: follow && followLocal));
        }
    }
}

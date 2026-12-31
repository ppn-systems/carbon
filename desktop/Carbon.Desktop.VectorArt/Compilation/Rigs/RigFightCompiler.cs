// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using Carbon.Desktop.Abstractions.World.Combat;
using Carbon.Desktop.VectorArt.Animation.Compiled;
using Carbon.Desktop.VectorArt.Animation.Poses;
using Carbon.Desktop.VectorArt.Dtos.Rigs;

namespace Carbon.Desktop.VectorArt.Compilation.Rigs;

/// <summary>Compiles what a rig's fight needs: the clips of its blows, how it dies and what it is made of.</summary>
internal static class RigFightCompiler
{
    public static string? MeleeClip(CvgEntityRigDto dto, Dictionary<string, CompiledVectorAnimation> animations, string filePath) =>
        string.IsNullOrWhiteSpace(dto.MeleeClip) || animations.ContainsKey(dto.MeleeClip)
            ? dto.MeleeClip
            : throw new InvalidDataException($"Rig '{dto.Id}' meleeClip '{dto.MeleeClip}' names no clip in {filePath}");

    public static float WindupTremble(CvgEntityRigDto dto) => MathF.Max(0f, dto.WindupTremble);

    public static Dictionary<ActionAnimationKind, string> SkillClips(
        CvgEntityRigDto dto,
        Dictionary<string, CompiledVectorAnimation> animations,
        string filePath)
    {
        Dictionary<ActionAnimationKind, string> map = [];
        foreach ((string id, string clip) in (IEnumerable<KeyValuePair<string, string>>?)dto.SkillClips ?? [])
        {
            ActionAnimationKind kind = ArtWord<ActionAnimationKind>.Read(id, ArtKind.Rig, dto.Id, "skillClips", filePath);
            map[kind] = animations.ContainsKey(clip)
                ? clip
                : throw new InvalidDataException($"Rig '{dto.Id}' skillClips '{id}' names no clip '{clip}' in {filePath}");
        }

        return map;
    }

    // A rig that names no style collapses.
    public static MonsterDeathStyle DeathStyle(CvgEntityRigDto dto, string filePath) =>
        string.IsNullOrEmpty(dto.DeathStyle)
            ? MonsterDeathStyle.Collapse
            : ArtWord<MonsterDeathStyle>.Read(dto.DeathStyle, ArtKind.Rig, dto.Id, "deathStyle", filePath);

    // A rig that names no material is flesh.
    public static ImpactMaterial ImpactMaterial(CvgEntityRigDto dto, string filePath) =>
        dto.ImpactMaterial is null
            ? Animation.Poses.ImpactMaterial.Flesh
            : ArtWord<ImpactMaterial>.Read(dto.ImpactMaterial, ArtKind.Rig, dto.Id, "impactMaterial", filePath);
}

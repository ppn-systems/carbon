// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using Carbon.App.VectorArt.Compiled;
using Carbon.App.VectorArt.Compiled.Rigs;
using Carbon.App.VectorArt.Dtos;
using Carbon.App.VectorArt.Dtos.Rigs;
using Carbon.Graphics.Batching.Common;

namespace Carbon.App.VectorArt.Compilation.Rigs;

/// <summary>Puts a creature rig together from what the compilers of its parts make of its file.</summary>
internal static class RigCompiler
{
    public static CompiledVectorRig Compile(
        string filePath,
        string title,
        byte level,
        string fallbackAccentHex,
        bool isElite = false,
        BuildShelf? builds = null,
        string? usualBuild = null)
    {
        CvgEntityRigDto dto = ArtDocument.Read(filePath, ArtKind.Rig, CvgJsonContext.Default.CvgEntityRigDto);
        Dictionary<string, CvgAnimationDto> clips = RigClipCompiler.Resolve(dto, filePath);
        if (dto.Shapes.Count == 0 || clips.Count == 0)
        {
            throw new InvalidDataException($"Rig '{dto.Id}' must define non-empty shapes and animations in {filePath}");
        }

        RigPhaseCompiler phases = new(dto, filePath);
        CompiledVectorShape[] shapes = phases.Calm();
        Dictionary<string, CompiledVectorAnimation> animations = CvgGeometryParser.CompileAnimations(clips);
        RigGrips grips = RigGripCompiler.Compile(dto);
        ColorRgba accent = CvgGeometryParser.ParseColor(
            !string.IsNullOrWhiteSpace(dto.AccentColor) ? dto.AccentColor : fallbackAccentHex,
            dto.Palette);
        RigMarkers markers = RigMarkerCompiler.Compile(dto, accent);

        string? word = dto.Build ?? usualBuild;
        Vector2[] pivots = CvgGeometryParser.CompilePivots(dto.BonePivots, dto.DesignHeight);
        return new CompiledVectorRig(
            dto.DesignHeight,
            dto.WorldHeight,
            pivots,
            shapes,
            animations)
        {
            Id = dto.Id,
            Title = title,
            Level = level,
            AccentColor = accent,
            HeadTopOffset = RigProportions.HeadTop(dto),
            SouthGrip = grips.South,
            SideGrip = grips.Side,
            NorthGrip = grips.North,
            SupportsModularHuman = dto.SupportsModularHuman,
            IsElite = isElite,
            SideBonePivots = CvgGeometryParser.CompileSidePivots(dto.SideBonePivots, pivots),
            Build = builds is null || word is null ? null : builds.Fit(word, dto.Id, filePath, dto.DesignHeight, animations),
            Markers = markers,
            Look = RigLookCompiler.Compile(dto, filePath),
            DrawnTop = RigProportions.DrawnTop(dto),
            SecondPhaseArt = phases.Phase(RigPhase.Second, markers.EyeGlow),
            RageArt = phases.Phase(RigPhase.Rage, markers.EyeGlow),
            FallenArt = phases.Phase(RigPhase.Fallen, markers.EyeGlow),
            StruckArt = phases.Phase(RigPhase.Struck, markers.EyeGlow),
            CapeSpring = RigSpringCompiler.Compile(dto.Secondary?.Cape),
            TailSpring = RigSpringCompiler.Compile(dto.Secondary?.Tail),
            Lights = RigLightCompiler.Compile(dto, dto.Lights, filePath),
            LowShapes = RigShapeCompiler.Low(dto.Shapes, shapes, dto, filePath),
            BustShapes = RigShapeCompiler.Bust(dto, filePath),
            Night = RigNightCompiler.Night(dto, filePath),
            MeleeClip = RigFightCompiler.MeleeClip(dto, animations, filePath),
            WindupTremble = RigFightCompiler.WindupTremble(dto),
            SkillClips = RigFightCompiler.SkillClips(dto, animations, filePath),
            DeathStyle = RigFightCompiler.DeathStyle(dto, filePath),
            ImpactMaterial = RigFightCompiler.ImpactMaterial(dto, filePath),
            TorsoWidthScale = RigProportions.TorsoWidthScale(dto, filePath),
            Arrival = dto.Arrival is null ? null : ArtWord<ArrivalKind>.Read(dto.Arrival, ArtKind.Rig, dto.Id, "arrival", filePath),
            Flies = dto.Flies,
            LavaDraught = Math.Clamp(dto.LavaDraught, 0f, 0.8f),
        };
    }
}

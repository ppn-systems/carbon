// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using Carbon.Desktop.VectorArt.Animation;
using Carbon.Desktop.VectorArt.Animation.Compiled;
using Carbon.Desktop.VectorArt.Animation.Motion;
using Carbon.Desktop.VectorArt.Dtos;
using Carbon.Desktop.VectorArt.Dtos.Rigs;

namespace Carbon.Desktop.VectorArt.Compilation;

/// <summary>The builds of the catalog, read before any rig, and fitted to each rig that names one (ADR-179).</summary>
internal sealed class BuildShelf
{
    private static readonly string[] s_gestures =
        ["hurt_front", "hurt_back", "fallen_front", "fallen_back", "notice", "give_up", "weary", "glad"];

    private readonly Dictionary<BuildKind, (CvgBuildDto Dto, string Path)> _builds = new(8);

    /// <summary>Reads the build at <paramref name="filePath"/> and puts it on the shelf under its <c>id</c>.</summary>
    public void Add(string filePath)
    {
        CvgBuildDto dto = ArtDocument.Read(filePath, ArtKind.Build, CvgJsonContext.Default.CvgBuildDto);
        BuildKind kind = ArtWord<BuildKind>.Read(dto.Id, ArtKind.Build, dto.Id, "id", filePath);
        foreach (string act in dto.Acts)
        {
            if (!dto.Gestures.ContainsKey(act))
            {
                throw new InvalidDataException($"Build '{dto.Id}' act '{act}' is none of its gestures in {filePath}");
            }
        }

        foreach (string gesture in s_gestures)
        {
            if (!dto.Gestures.ContainsKey(gesture))
            {
                throw new InvalidDataException($"Build '{dto.Id}' lacks the gesture '{gesture}' in {filePath}");
            }
        }

        foreach (string leg in dto.Legs)
        {
            RequireBone(leg, dto.Id, filePath);
        }

        foreach (CvgAnimationDto gesture in dto.Gestures.Values)
        {
            foreach (CvgKeyframeDto key in gesture.Tracks)
            {
                foreach (string bone in key.Bones.Keys)
                {
                    RequireBone(bone, dto.Id, filePath);
                }
            }
        }

        _builds[kind] = (dto, filePath);
    }

    /// <summary>
    /// Fits the build named by <paramref name="word"/> to a rig: offsets scale with its design height, and a clip of the
    /// rig's own with a gesture's name wins over the build's.
    /// </summary>
    /// <param name="word">The rig's <c>build</c> word.</param>
    /// <param name="rigId">The rig, for a refusal.</param>
    /// <param name="filePath">The rig's file, for a refusal.</param>
    /// <param name="designHeight">The rig's design height.</param>
    /// <param name="own">The rig's own clips.</param>
    public CompiledBuild Fit(
        string word, string rigId, string filePath, float designHeight, Dictionary<string, CompiledVectorAnimation> own)
    {
        BuildKind kind = ArtWord<BuildKind>.Read(word, ArtKind.Rig, rigId, "build", filePath);
        if (!_builds.TryGetValue(kind, out (CvgBuildDto Dto, string Path) build))
        {
            throw new InvalidDataException($"Rig '{rigId}' names build '{word}', which the catalog does not list, in {filePath}");
        }

        CvgBuildDto dto = build.Dto;
        Dictionary<string, CompiledVectorAnimation> gestures = CvgGeometryParser.CompileAnimations(dto.Gestures);
        float scale = designHeight / MathF.Max(1f, dto.DesignHeight);
        CompiledVectorAnimation[] acts = new CompiledVectorAnimation[dto.Acts.Count];
        for (int i = 0; i < acts.Length; i++)
        {
            acts[i] = Own(dto.Acts[i]);
        }

        VectorBoneId[] legs = new VectorBoneId[dto.Legs.Count];
        for (int i = 0; i < legs.Length; i++)
        {
            legs[i] = CvgGeometryParser.ParseBone(dto.Legs[i]);
        }

        BodyWeightProfile weight = new(
            dto.Weight.StartSeconds,
            dto.Weight.StopSeconds,
            dto.Weight.SinkPixels,
            dto.Weight.StartLeanDeg * (MathF.PI / 180f),
            dto.Weight.StopLeanDeg * (MathF.PI / 180f));
        BodyGestures body = new()
        {
            HurtFront = Own("hurt_front"),
            HurtBack = Own("hurt_back"),
            FallenFront = Own("fallen_front"),
            FallenBack = Own("fallen_back"),
            Notice = Own("notice"),
            GiveUp = Own("give_up"),
            Weary = Own("weary"),
            Glad = Own("glad"),
        };
        return new CompiledBuild(kind, legs, weight, acts, body);

        CompiledVectorAnimation Own(string name) =>
            own.TryGetValue(name, out CompiledVectorAnimation? mine) ? mine : Scaled(gestures[name], scale);
    }

    // A shape file's unknown bone falls to the body; a build moves bones, so a mistyped one is refused.
    private static void RequireBone(string word, string buildId, string filePath)
    {
        if (CvgGeometryParser.KnownBone(word) is null)
        {
            throw new InvalidDataException($"Build '{buildId}' names no bone '{word}' in {filePath}");
        }
    }

    // The offsets of a gesture are lengths, so they grow with the rig; turns and scales do not.
    private static CompiledVectorAnimation Scaled(CompiledVectorAnimation clip, float scale)
    {
        CompiledKeyframe[] keys = new CompiledKeyframe[clip.Keyframes.Length];
        for (int k = 0; k < keys.Length; k++)
        {
            BonePose[] bones = (BonePose[])clip.Keyframes[k].Bones.Clone();
            for (int b = 0; b < bones.Length; b++)
            {
                bones[b].Dx *= scale;
                bones[b].Dy *= scale;
            }

            keys[k] = new CompiledKeyframe(clip.Keyframes[k].Time, bones, clip.Keyframes[k].Ease);
        }

        return new CompiledVectorAnimation(clip.Duration, clip.Loop, keys);
    }
}

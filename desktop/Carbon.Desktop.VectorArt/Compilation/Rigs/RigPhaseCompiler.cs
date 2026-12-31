// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using Carbon.Desktop.VectorArt.Animation.Compiled;
using Carbon.Desktop.VectorArt.Compiled;
using Carbon.Desktop.VectorArt.Dtos;
using Carbon.Desktop.VectorArt.Dtos.Rigs;
using Carbon.Desktop.VectorArt.Rendering.Shapes;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.VectorArt.Compilation.Rigs;

/// <summary>Compiles the shape list of each boss phase from a rig's <c>phasePalettes</c> and shape tags.</summary>
internal sealed class RigPhaseCompiler
{
    private const string SecondKey = "phase2";
    private const string RageKey = "rage";
    private const string IntactTag = "intact";
    private const string EyeKey = "eye";

    private readonly CvgEntityRigDto _rig;
    private readonly string _filePath;

    public RigPhaseCompiler(CvgEntityRigDto rig, string filePath)
    {
        _rig = rig;
        _filePath = filePath;
        foreach (CvgShapeDto shape in rig.Shapes)
        {
            if (shape.Tag is not (null or SecondKey or RageKey or IntactTag or RigShapeCompiler.SparkTag or RigShapeCompiler.BesideTag or RigShapeCompiler.DayTag))
            {
                throw new InvalidDataException($"Rig '{rig.Id}' shape tag '{shape.Tag}' must be {SecondKey}, {RageKey}, {IntactTag}, {RigShapeCompiler.SparkTag}, {RigShapeCompiler.BesideTag} or {RigShapeCompiler.DayTag} in {filePath}");
            }
        }

        foreach (string key in (IEnumerable<string>?)rig.PhasePalettes?.Keys ?? [])
        {
            if (key is not (SecondKey or RageKey))
            {
                throw new InvalidDataException($"Rig '{rig.Id}' phasePalettes key '{key}' must be {SecondKey} or {RageKey} in {filePath}");
            }
        }
    }

    /// <summary>The rig as drawn when nothing is going on.</summary>
    public CompiledVectorShape[] Calm() => this.Compile(RigPhase.Calm, _rig.Palette);

    /// <summary>The look of <paramref name="phase"/>, or <see langword="null"/> when the file declares none.</summary>
    public RigPhaseArt? Phase(RigPhase phase, ColorRgba calmEyeGlow)
    {
        Dictionary<string, string>? swaps = null;
        _ = _rig.PhasePalettes?.TryGetValue(phase == RigPhase.Rage ? RageKey : SecondKey, out swaps);
        if (swaps is null && !_rig.Shapes.Exists(static s => s.Tag is SecondKey or RageKey or IntactTag))
        {
            return null;
        }

        Dictionary<string, string> palette = new(_rig.Palette, StringComparer.Ordinal);
        foreach ((string name, string color) in (IEnumerable<KeyValuePair<string, string>>?)swaps ?? [])
        {
            palette[name] = color;
        }

        ColorRgba glow = swaps is not null && swaps.TryGetValue(EyeKey, out string? eye)
            ? CvgGeometryParser.ParseColor(eye, palette)
            : calmEyeGlow;
        return new RigPhaseArt(this.Compile(phase, palette), this.Compile(RigPhase.Calm, palette), glow);
    }

    private CompiledVectorShape[] Compile(RigPhase tags, Dictionary<string, string> palette)
    {
        List<CvgShapeDto> shown = _rig.Shapes.FindAll(s => s.Tag switch
        {
            SecondKey => tags is RigPhase.Second or RigPhase.Rage,
            RageKey => tags == RigPhase.Rage,
            IntactTag => tags != RigPhase.Rage,
            _ => true,
        });
        CompiledVectorShape[] shapes = CvgGeometryParser.CompileShapes(shown, palette, _filePath);
        CelBandSelection.FlattenSmallShapes(shapes);
        return shapes;
    }
}

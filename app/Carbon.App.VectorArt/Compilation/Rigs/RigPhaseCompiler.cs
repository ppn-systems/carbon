// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using Carbon.App.VectorArt.Compiled;
using Carbon.App.VectorArt.Compiled.Rigs;
using Carbon.App.VectorArt.Dtos;
using Carbon.App.VectorArt.Dtos.Rigs;
using Carbon.Graphics.Batching.Common;

namespace Carbon.App.VectorArt.Compilation.Rigs;

/// <summary>Compiles the shape list of each boss phase and of the dead look from a rig's <c>phasePalettes</c> and shape tags.</summary>
internal sealed class RigPhaseCompiler
{
    private const string SecondKey = "phase2";
    private const string RageKey = "rage";
    private const string FallenKey = "fallen";
    private const string StruckKey = "struck";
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
            if (key is not (SecondKey or RageKey or FallenKey or StruckKey))
            {
                throw new InvalidDataException($"Rig '{rig.Id}' phasePalettes key '{key}' must be {SecondKey}, {RageKey}, {FallenKey} or {StruckKey} in {filePath}");
            }
        }
    }

    /// <summary>The rig as drawn when nothing is going on.</summary>
    public CompiledVectorShape[] Calm() => this.Compile(RigPhase.Calm, _rig.Palette);

    /// <summary>The look of <paramref name="phase"/>, or <see langword="null"/> when the file declares none.</summary>
    public RigPhaseArt? Phase(RigPhase phase, ColorRgba calmEyeGlow)
    {
        Dictionary<string, string>? swaps = null;
        string key = phase switch
        {
            RigPhase.Rage => RageKey,
            RigPhase.Fallen => FallenKey,
            RigPhase.Struck => StruckKey,
            RigPhase.Calm or RigPhase.Second or _ => SecondKey,
        };
        _ = _rig.PhasePalettes?.TryGetValue(key, out swaps);

        // Tagged shapes alone make a boss phase; the dead and the struck looks are only ever a palette.
        if (swaps is null && (phase is RigPhase.Fallen or RigPhase.Struck || !_rig.Shapes.Exists(static s => s.Tag is SecondKey or RageKey or IntactTag)))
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

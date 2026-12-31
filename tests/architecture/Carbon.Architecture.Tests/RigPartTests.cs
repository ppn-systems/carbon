// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Xunit;

namespace Carbon.Architecture.Tests;

/// <summary>
/// The painters the rig renderer calls take what they need through their parameters and never reach back into it
/// (prompt 143), so the renderer can change its walk without touching them and they can be changed side by side.
/// </summary>
public sealed class RigPartTests
{
    private const string Renderer = "VectorRigRenderer";

    private static readonly string[] s_parts =
    [
        "Characters/Armor/ArmorFinish.cs",
        "Characters/Armor/CapeRenderer.cs",
        "Characters/Face/FaceRenderer.cs",
        "Characters/Face/HairRenderer.cs",
        "Characters/Armor/HeadArmorPainter.cs",
        "Characters/Armor/LegArmorPainter.cs",
        "Characters/Armor/TorsoArmorPainter.cs",
        "Items/EffectDetail.cs",
        "Rendering/Rigs/HeldInHand.cs",
        "Rendering/Rigs/HeldItemRenderer.cs",
        "Rendering/Shapes/HitFlash.cs",
        "Rendering/Rigs/ItemShapePainter.cs",
        "Rendering/PortraitFit.cs",
        "Rendering/Rigs/RigFigure.cs",
        "Rendering/Rigs/RigInk.cs",
        "Rendering/Rigs/RigOverlayPainter.cs",
        "Rendering/Rigs/RigPass.cs",
        "Rendering/Rigs/RigShapeChoice.cs",
        "Rendering/Shapes/ShapeColouring.cs",
        "Rendering/Shapes/ShapeListPainter.cs",
        "Rendering/Shapes/ShapePainter.cs",
        "Rendering/Shapes/ShapePlacement.cs",
    ];

    [Fact]
    public void RigParts_ShouldNotReachBackIntoTheRenderer()
    {
        string root = Path.Combine(RepositoryLayout.Root, "desktop", "Carbon.Desktop.VectorArt");

        Violations.ShouldBeEmpty(
            s_parts.SelectMany(part => Uses(File.ReadLines(Path.Combine(root, part))).Select(line => $"{part}: {line}")),
            "a painter gets what it needs through its parameters; move the shared piece out of the renderer");
    }

    [Fact]
    public void Uses_CodeThatNamesTheRenderer_IsFoundAndCommentsAreNot()
    {
        string[] source = [$"/// <see cref=\"{Renderer}\"/>", $"    // {Renderer}", $"    {Renderer}.ApplyHitFlash(color, 1f);"];

        Assert.Equal([$"{Renderer}.ApplyHitFlash(color, 1f);"], Uses(source));
    }

    private static IEnumerable<string> Uses(IEnumerable<string> lines) =>
        lines.Select(line => line.Trim())
            .Where(line => !line.StartsWith("//", StringComparison.Ordinal) && line.Contains(Renderer, StringComparison.Ordinal));
}

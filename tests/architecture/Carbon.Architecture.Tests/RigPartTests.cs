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
        "Characters/ArmorFinish.cs",
        "Characters/CapeRenderer.cs",
        "Characters/FaceRenderer.cs",
        "Characters/HairRenderer.cs",
        "Characters/HeadArmorPainter.cs",
        "Characters/LegArmorPainter.cs",
        "Characters/TorsoArmorPainter.cs",
        "Items/EffectDetail.cs",
        "Rendering/HeldInHand.cs",
        "Rendering/HeldItemRenderer.cs",
        "Rendering/HitFlash.cs",
        "Rendering/ItemShapePainter.cs",
        "Rendering/PortraitFit.cs",
        "Rendering/RigFigure.cs",
        "Rendering/RigOverlayPainter.cs",
        "Rendering/RigPass.cs",
        "Rendering/RigShapeChoice.cs",
        "Rendering/RigSpace.cs",
        "Rendering/ShapeColouring.cs",
        "Rendering/ShapeListPainter.cs",
        "Rendering/ShapePainter.cs",
        "Rendering/ShapePlacement.cs",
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

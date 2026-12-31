// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Compilation;
using Carbon.Desktop.VectorArt.Compiled.Rigs;

namespace Carbon.Desktop.Tests;

/// <summary>The shipped monster rigs for the tests of what a body shows.</summary>
internal static class MoodStage
{
    public static VectorArtLibrary Art { get; } = VectorArtLibrary.LoadFromDirectory(VectorArtValidator.TryFindArtRootDirectory()!);

    public static CompiledVectorRig Rig(ushort archetype) =>
        Art.TryGetMonster(archetype, out CompiledVectorRig? rig) ? rig : throw new System.InvalidOperationException($"no rig {archetype}");
}

// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Animation.Compiled;
using Carbon.Desktop.VectorArt.Compilation;

namespace Carbon.Desktop.Tests;

/// <summary>The shipped vector art and the two hero rigs, loaded once for the hero tests.</summary>
internal static class HeroArt
{
    private static readonly Lazy<VectorArtLibrary> s_art = new(() =>
        VectorArtLibrary.LoadFromDirectory(VectorArtValidator.TryFindArtRootDirectory() ?? throw new InvalidOperationException("art root not found")));

    public static VectorArtLibrary Library => s_art.Value;

    private static readonly Lazy<CompiledVectorRig> s_male = new(() => Load("characters/base_hero.cvg.json"));
    private static readonly Lazy<CompiledVectorRig> s_female = new(() => Load("characters/human_female.cvg.json"));

    /// <summary>The rig of a hero file, without building its path (the allocation probe draws through this).</summary>
    public static CompiledVectorRig Rig(string file) =>
        string.Equals(file, "human_female.cvg.json", StringComparison.Ordinal) ? s_female.Value : s_male.Value;

    private static CompiledVectorRig Load(string path) =>
        Library.TryGetCharacterRig(path, out CompiledVectorRig? rig) ? rig : throw new InvalidOperationException(path);
}

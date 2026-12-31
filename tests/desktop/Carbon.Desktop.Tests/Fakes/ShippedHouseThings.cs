// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Compilation;
using Carbon.Desktop.VectorArt.Compiled;

namespace Carbon.Desktop.Tests.Fakes;

/// <summary>The things of houses the game ships, read once.</summary>
internal static class ShippedHouseThings
{
    public static IReadOnlyList<CompiledHouseArt> All { get; } =
        VectorArtLibrary.LoadFromDirectory(VectorArtValidator.TryFindArtRootDirectory()!).HouseThings;
}

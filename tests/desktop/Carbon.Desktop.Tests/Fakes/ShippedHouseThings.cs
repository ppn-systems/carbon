// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.App.VectorArt;
using Carbon.App.VectorArt.Compiled;

namespace Carbon.Desktop.Tests.Fakes;

/// <summary>The things of houses the game ships, read once.</summary>
internal static class ShippedHouseThings
{
    public static IReadOnlyList<CompiledHouseArt> All { get; } =
        VectorArtLibrary.LoadFromDirectory(VectorArtValidator.TryFindArtRootDirectory(TestMachine.Resources)!).HouseThings;
}

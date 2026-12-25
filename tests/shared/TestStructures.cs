// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Maps.Building.Structures;

namespace Carbon.Maps.Tests;

/// <summary>The shipped structure catalog, parsed once for the tests that load chunk deltas.</summary>
internal static class TestStructures
{
    public static StructureCatalog Shipped { get; } = StructureCatalog.LoadEmbedded();
}

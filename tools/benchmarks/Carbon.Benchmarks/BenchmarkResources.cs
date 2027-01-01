// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using Carbon.App.Abstractions.Configuration;

namespace Carbon.Benchmarks;

/// <summary>Where a benchmark finds the shipped resources: beside its executable or above the working directory.</summary>
internal static class BenchmarkResources
{
    public static ResourceRoots Roots() => new(AppContext.BaseDirectory, Directory.GetCurrentDirectory());
}

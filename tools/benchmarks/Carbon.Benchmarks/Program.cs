// Copyright (c) 2026 PPN Systems. All rights reserved.

using BenchmarkDotNet.Running;

namespace Carbon.Benchmarks;

/// <summary>Entry point: <c>dotnet run -c Release -- --filter *</c> picks benchmarks via BenchmarkDotNet's switcher.</summary>
public static class Program
{
    /// <summary>Runs the benchmarks selected by <paramref name="args"/>.</summary>
    /// <param name="args">BenchmarkDotNet command-line arguments.</param>
    public static void Main(string[] args) =>
        BenchmarkSwitcher.FromAssembly(typeof(Program).Assembly).Run(args);
}

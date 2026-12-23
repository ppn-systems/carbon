// Copyright (c) 2026 PPN Systems. All rights reserved.

using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>
/// <c>GameText.Current</c> is process-wide, and almost any test that reads a label depends on it. A test that changes it
/// joins this collection, which never runs beside another one: sharing a collection alone would only keep the writers
/// apart, while the readers in other classes kept running.
/// </summary>
[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class GameTextGroup
{
    /// <summary>Collection name.</summary>
    public const string Name = "GameText";
}

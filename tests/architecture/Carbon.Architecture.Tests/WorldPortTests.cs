// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Carbon.Abstractions.World;
using Carbon.Contracts.Common;
using Xunit;

namespace Carbon.Architecture.Tests;

/// <summary>
/// ADR-017 D7: world ports used by packet handlers expose mutations only as tick-queued <c>Submit*Async</c> commands,
/// never as synchronous <c>Try*</c> methods that would mutate the world on a network I/O thread.
/// </summary>
public sealed class WorldPortTests
{
    [Fact]
    public void WorldPorts_ShouldNotExposeNewSynchronousMutators()
    {
        Violations.ShouldBeEmpty(
            FindSyncMutators(),
            "handlers must submit mutations to the tick queue (ADR-017); expose a Submit*Async method instead");
    }

    /// <summary>
    /// Synchronous mutators: <c>Try*</c> methods on <c>Carbon.Abstractions.World</c> interfaces returning a mutation
    /// result (<see cref="OpStatus"/> or <see cref="WorldMutationOutcome"/>). Queries returning <c>bool</c> and the session
    /// lifecycle (<c>TryEnterWorld</c>, which ADR-017 D8 keeps synchronous) are not mutators in this sense.
    /// </summary>
    private static IEnumerable<string> FindSyncMutators()
    {
        string? worldNs = typeof(IWorldChunkService).Namespace;
        return typeof(IWorldChunkService).Assembly.GetExportedTypes()
            .Where(t => t.IsInterface &&
                        t.Namespace is not null &&
                        (t.Namespace == worldNs || t.Namespace.StartsWith(worldNs + ".", StringComparison.Ordinal)))
            .SelectMany(t => t.GetMethods(BindingFlags.Public | BindingFlags.Instance)
                .Where(m => m.Name.StartsWith("Try", StringComparison.Ordinal) &&
                            (m.ReturnType == typeof(OpStatus) || m.ReturnType == typeof(WorldMutationOutcome)))
                .Select(m => $"{t.Name}.{m.Name}"));
    }
}

// Copyright (c) 2026 PPN Systems. All rights reserved.

using Xunit;

namespace Carbon.Host.Tests;

/// <summary>
/// Serializes tests that swap process-wide <c>PacketRegistry.Manager</c> so parallel fixtures never overwrite each
/// other's pool manager.
/// </summary>
[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class PacketRegistryTestGroup
{
    /// <summary>Name of the xUnit collection guarding <c>PacketRegistry.Configure</c>.</summary>
    public const string Name = "PacketRegistry";
}

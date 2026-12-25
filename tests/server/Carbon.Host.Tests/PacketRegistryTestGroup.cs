// Copyright (c) 2026 PPN Systems. All rights reserved.

using Xunit;

namespace Carbon.Host.Tests;

/// <summary>
/// The classes that change state of the whole process run alone: they configure the packet registry
/// (<c>PacketRegistry.Configure</c>) or the object pools, or activate a server, which sets both and registers its hub
/// (ADR-043). A class that runs alone for another reason says it at its attribute. Every other class runs beside the
/// rest; <c>HostCollectionGuardTests</c> keeps the list honest.
/// </summary>
[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class PacketRegistryTestGroup
{
    /// <summary>Name of the xUnit collection for the classes that change state of the process.</summary>
    public const string Name = "PacketRegistry";
}

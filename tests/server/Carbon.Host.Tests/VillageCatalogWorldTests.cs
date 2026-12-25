// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World;
using Carbon.Maps.Building.Structures;
using FluentAssertions;
using Xunit;
using Carbon.Testing;

namespace Carbon.Host.Tests;

/// <summary>
/// The server plans villages with the <c>structures.json</c> it serves (the one it builds with), not the copy compiled
/// into <c>Carbon.Maps</c>, so a client planning with its synced copy lays out the same villages.
/// </summary>
public sealed class VillageCatalogWorldTests
{
    [Fact]
    public void Generator_ServedCatalog_PlansVillagesWithTheSameCatalogItBuildsWith()
    {
        StructureCatalog served = StructureCatalog.LoadEmbedded();

        AuthoritativeWorld world = TestWorld.Create(new RecordingOutboundSink(), d => d with
        {
            Entropy = TestGameplayEntropy.Create(1337UL),
            StructureCatalog = served,
        });

        world.Generator.Structures.Should().BeSameAs(served);
    }
}

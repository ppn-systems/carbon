// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using System.Threading.Tasks;
using Carbon.Contracts.Common;
using Carbon.Contracts.Entities;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Networking.Session;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>A frame in which nothing happens allocates nothing, however often it reads what is around it.</summary>
public sealed class QuietFrameAllocationTests
{
    [Fact]
    public async Task RemoteEntities_WithSomebodyInView_RebuildEveryFrameWithoutAllocating()
    {
        string cacheDir = Path.Combine(Path.GetTempPath(), $"carbon-quiet-frame-{Guid.NewGuid():N}");
        try
        {
            MultiplayerSession session = new(new DesktopOptions { ConfigCacheDirectory = cacheDir });
            await using (session.ConfigureAwait(true))
            {
                session.ApplyConfigCatalog(SyncedStructureCatalogTests.Catalog(1, SyncedStructureCatalogTests.ShippedJson()));
                ((IWorldInboxSink)session).ApplyZoneTransfer(WorldInboxEvent.ForZoneTransfer(
                    playerNetworkId: 9UL,
                    worldId: "skyhaven",
                    worldKind: WorldKind.TownHub,
                    generatorKind: "skyhaven",
                    worldSeed: 50501UL,
                    frequency: 0.02f,
                    position: Vector2.Zero));
                for (ulong id = 9001UL; id <= 9008UL; id++)
                {
                    using Contracts.Entities.S2C.EntitySpawn spawn = new()
                    {
                        NetworkId = id,
                        Kind = EntityKind.Monster,
                        ArchetypeId = 101,
                        Name = "Wild Slime",
                        PositionX = 32f,
                        Radius = 7f,
                        CurrentHealth = 50f,
                        MaxHealth = 50f,
                        Level = 1,
                    };
                    session.OnEntitySpawn(spawn);
                }

                int seen = 0;
                AllocationResult result = AllocationProbe.Measure(600, warmupIterations: 120, _ =>
                {
                    session.Update(1.0 / 60.0, Vector2.Zero, sprint: false);
                    IReadOnlyList<RemoteEntityView> views = session.RemoteEntities;
                    seen = views.Count;
                });

                seen.Should().Be(8);
                result.Bytes.Should().Be(0L, result.ToString());
            }
        }
        finally
        {
            if (Directory.Exists(cacheDir))
            {
                Directory.Delete(cacheDir, recursive: true);
            }
        }
    }
}

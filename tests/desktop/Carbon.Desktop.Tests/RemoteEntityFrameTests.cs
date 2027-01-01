// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Numerics;
using System.Threading.Tasks;
using Carbon.App.Abstractions.Configuration.Launch;
using Carbon.App.Networking.Configuration;
using Carbon.App.Networking.Core;
using Carbon.App.Networking.Replication;
using Carbon.App.Networking.Session;
using Carbon.Contracts.Common.Worlds;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>What the frame does to the other players and monsters when no packet arrives.</summary>
public sealed class RemoteEntityFrameTests
{
    [Fact]
    public async Task Update_WithNoPacket_RebuildsTheRemoteViews()
    {
        string cacheDir = Path.Combine(Path.GetTempPath(), $"carbon-remote-frame-{Guid.NewGuid():N}");
        try
        {
            MultiplayerSession session = new(new ServerOptions(), new PathOptions(TestMachine.NewPlayerFolder(), TestMachine.FindModsFolder) { ConfigCacheDirectory = cacheDir });
            await using (session.ConfigureAwait(true))
            {
                session.Feature<GameConfigSession>().Apply(SyncedStructureCatalogTests.Catalog(1, SyncedStructureCatalogTests.ShippedJson()));
                session.Parts.Scene.Inbox.ApplyZoneTransfer(WorldInboxEvent.ForZoneTransfer(
                    playerNetworkId: 9UL,
                    worldId: "skyhaven",
                    worldKind: WorldKind.TownHub,
                    generatorKind: "skyhaven",
                    worldSeed: 50501UL,
                    frequency: 0.02f,
                    position: Vector2.Zero));
                using Contracts.Entities.Presence.S2C.EntityEnteredViewEvent spawn = new()
                {
                    NetworkId = 9001UL,
                    Kind = Contracts.Entities.Presence.EntityKind.Monster,
                    ArchetypeId = 101,
                    Name = "Wild Slime",
                    PositionX = 32f,
                    Radius = 7f,
                    CurrentHealth = 50f,
                    MaxHealth = 50f,
                    Level = 1,
                };
                session.Feature<RemoteEntitySession>().OnEntityEnteredViewEvent(spawn);
                session.RemoteEntities.Should().ContainSingle().Which.SpawnAgeSeconds.Should().Be(0f);

                session.Update(0.5, Vector2.Zero, sprint: false);

                session.RemoteEntities.Should().ContainSingle().Which.SpawnAgeSeconds.Should().Be(0.5f);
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

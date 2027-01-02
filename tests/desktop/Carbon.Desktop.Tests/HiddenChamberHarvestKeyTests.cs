// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using System.Threading.Tasks;
using Carbon.App.Abstractions.Configuration.Launch;
using Carbon.App.Networking.Core;
using Carbon.App.Networking.Session;
using Carbon.Configuration;
using Carbon.Configuration.Catalog;
using Carbon.Contracts.Common.Worlds;
using Carbon.Desktop.Tests.RecordedRun;
using Carbon.Maps.Caverns;
using Carbon.Maps.Caverns.Hidden;
using Carbon.Maps.Data;
using Carbon.Maps.Generators;
using Carbon.Maps.Worlds;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>ADR-228 D11: the "harvest nearby" key finds nothing behind a standing cracked wall.</summary>
[Collection("GameText")]
public sealed class HiddenChamberHarvestKeyTests : IAsyncDisposable
{
    private readonly string _cache = Path.Combine(Path.GetTempPath(), $"carbon-chamber-{Guid.NewGuid():N}");
    private readonly MultiplayerSession _session;
    private readonly JoinRunFeatures _features;

    public HiddenChamberHarvestKeyTests()
    {
        _session = new MultiplayerSession(new ServerOptions(), new PathOptions(TestMachine.NewPlayerFolder(), TestMachine.FindModsFolder) { ConfigCacheDirectory = _cache }, new ManualClock());
        _features = new JoinRunFeatures(_session);
    }

    public async ValueTask DisposeAsync()
    {
        _features.Dispose();
        await _session.DisposeAsync().ConfigureAwait(false);
    }

    [Fact]
    public async Task HarvestKey_BesideAStoneInAChamber_SwingsAtItOnlyOnceTheWallIsDown()
    {
        ScriptedWorldServer server = await ScriptedWorldServer.StartAsync().ConfigureAwait(true);
        await using System.Runtime.CompilerServices.ConfiguredAsyncDisposable held = server.ConfigureAwait(true);
        _features.SignIn(server.Client, Catalog());
        this.Enter(Vector2.Zero);
        HiddenChamberSite chamber = this.FirstChamber();
        (int x, int y) = this.StoneIn(chamber);
        this.Enter(new Vector2(x + 1.5f, y + 0.5f) * _session.ChunkWorld.TileSize);
        (x, y) = this.StoneIn(chamber);

        _session.TryHarvestNearbyProp().Should().BeFalse("the wall stands");
        (int wx, int wy) = chamber.Wall[0];
        _session.ChunkWorld.PropEdits.Strikes.TryDamagePropAt(wx, wy, 100_000f, toolHarvestTier: 3, respawnAtTick: 0UL, out _).Should().BeTrue();

        _session.TryHarvestNearbyProp().Should().BeTrue("the stone is beside the hero");
    }

    private void Enter(Vector2 position) =>
        _session.Parts.Scene.Inbox.ApplyZoneTransfer(WorldInboxEvent.ForZoneTransfer(
            playerNetworkId: 9UL,
            worldId: "caverns",
            worldKind: WorldKind.Dungeon,
            generatorKind: WorldGeneratorKinds.Cavern,
            worldSeed: 1337UL,
            frequency: ProceduralWorldGenerator.DefaultFrequency,
            position: position));

    private HiddenChamberSite FirstChamber()
    {
        ICavernPocketSites sites = (ICavernPocketSites)_session.ChunkWorld.Generator;
        for (int cy = -4; cy <= 4; cy++)
        {
            for (int cx = -4; cx <= 4; cx++)
            {
                if (sites.HiddenChamberOf(cx, cy) is { } chamber)
                {
                    return chamber;
                }
            }
        }

        throw new InvalidOperationException("The seed has no hidden chamber near its start.");
    }

    private (int X, int Y) StoneIn(HiddenChamberSite chamber)
    {
        foreach ((int x, int y) in chamber.Floor)
        {
            if (_session.ChunkWorld.Props.TryGetPropAt(x, y, out MapProp prop) && prop.Destructibility.IsDestructible)
            {
                return (x, y);
            }
        }

        throw new InvalidOperationException("The chamber holds no stone.");
    }

    private static ConfigCatalog Catalog()
    {
        List<ConfigCatalogEntry> entries = [];
        foreach (string name in (string[])["structures", "status_effects", "items", "recipes", "enhancement", "repair", "food", "needs"])
        {
            byte[] utf8 = File.ReadAllBytes(RepositoryPaths.ConfigFile(name + ".json"));
            entries.Add(new ConfigCatalogEntry(name, ConfigContentHash.Compute(utf8), 1U, utf8));
        }

        return new ConfigCatalog(1U, [.. entries]);
    }
}

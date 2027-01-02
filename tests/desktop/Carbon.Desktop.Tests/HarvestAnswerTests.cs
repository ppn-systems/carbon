// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using System.Reflection;
using System.Threading.Tasks;
using Carbon.App.Abstractions.Configuration.Launch;
using Carbon.App.Networking.Core;
using Carbon.App.Networking.Player.Inventory;
using Carbon.App.Networking.Session;
using Carbon.Configuration;
using Carbon.Configuration.Catalog;
using Carbon.Contracts.Common.Items;
using Carbon.Contracts.Common.Worlds;
using Carbon.Contracts.Items.Inventory.S2C;
using Carbon.Contracts.Maps.Travel.S2C;
using Carbon.Desktop.Tests.RecordedRun;
using Carbon.Maps.Data;
using Carbon.Maps.Generators;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>
/// What the harvest key's answer tells the hero: the first news of the struck tile is the strike's own, even out of a
/// swing's reach, and nothing after it is, in this world or another.
/// </summary>
[Collection("GameText")]
public sealed class HarvestAnswerTests : IAsyncDisposable
{
    private const ulong Seed = 50501UL;

    private readonly string _cache = Path.Combine(Path.GetTempPath(), $"carbon-harvest-{Guid.NewGuid():N}");
    private readonly MultiplayerSession _session;
    private readonly JoinRunFeatures _features;
    private ScriptedWorldServer _server = null!;
    private int _x;
    private int _y;
    private float _full;

    public HarvestAnswerTests()
    {
        _session = new MultiplayerSession(new ServerOptions(), new PathOptions(TestMachine.NewPlayerFolder(), TestMachine.FindModsFolder) { ConfigCacheDirectory = _cache }, new ManualClock());
        _features = new JoinRunFeatures(_session);
    }

    private IWorldInboxSink Sink => _session.Parts.Scene.Inbox;

    public async ValueTask DisposeAsync()
    {
        await _session.DisposeAsync().ConfigureAwait(false);
        if (_server is not null)
        {
            await _server.DisposeAsync().ConfigureAwait(false);
        }

        _features.Dispose();
        if (Directory.Exists(_cache))
        {
            Directory.Delete(_cache, recursive: true);
        }
    }

    [Fact]
    public async Task Harvest_ItsNews_IsAnsweredOnce()
    {
        await this.StrikeTheStoneAsync().ConfigureAwait(true);

        this.StandFarOff();
        this.News();
        this.News();

        _session.Feedback.Notices.Should().ContainSingle("a second blow on the tile is somebody else's");
    }

    [Fact]
    public async Task Harvest_SameTileAfterAJourney_IsNotTheHeros()
    {
        await this.StrikeTheStoneAsync().ConfigureAwait(true);

        using (WorldZoneTransferredEvent transfer = new()
        {
            PlayerNetworkId = 10UL,
            WorldId = "overworld_2",
            WorldKind = WorldKind.Overworld,
            GeneratorKind = "procedural",
            WorldSeed = Seed,
            Frequency = ProceduralWorldGenerator.DefaultFrequency,
            PositionX = this.Stone.X,
            PositionY = this.Stone.Y,
        })
        {
            _features.Take(transfer);
        }

        _session.ReplicatedWorld.Drain(_session.Parts.Scene.Inbox);
        this.StandFarOff();
        this.News();

        _session.Feedback.Notices.Should().BeEmpty();
    }

    [Fact]
    public async Task Harvest_SameTileAfterASignOut_IsNotTheHeros()
    {
        await this.StrikeTheStoneAsync().ConfigureAwait(true);

        Vector2 stone = this.Stone;
        await _session.LogoutAsync().ConfigureAwait(true);
        _features.SignInAgain();
        this.Enter(stone);
        this.StandFarOff();
        this.News();

        _session.Feedback.Notices.Should().BeEmpty();
    }

    private Vector2 Stone => new((_x + 0.5f) * _session.ChunkWorld.TileSize, (_y + 0.5f) * _session.ChunkWorld.TileSize);

    private async Task StrikeTheStoneAsync()
    {
        _server = await ScriptedWorldServer.StartAsync().ConfigureAwait(true);
        _features.SignIn(_server.Client, Catalog());
        this.Enter(new Vector2(16f, 16f));
        (_x, _y) = this.FindHardStone();
        this.Enter(this.Stone);
        _session.ChunkWorld.Props.TryGetPropAt(_x, _y, out MapProp prop).Should().BeTrue();
        _full = prop.Destructibility.CurrentDurability;
        using (InventorySlotChangedEvent held = new()
        {
            Slot = new ItemSlotWire
            {
                SlotIndex = 0,
                Stack = new ItemStackWire { ItemId = (ushort)_session.Items.Rules.ItemCatalog.ResolveId("wood_pickaxe"), Quantity = 1, Durability = 100f },
            },
        })
        {
            _session.Feature<InventorySession>().OnSlotChanged(held);
        }

        _session.TryHarvestNearbyProp().Should().BeTrue("a stone is underfoot");
        _session.Feedback.Notices.Clear();
    }

    private void Enter(Vector2 position)
    {
        this.Sink.ApplyZoneTransfer(WorldInboxEvent.ForZoneTransfer(
            playerNetworkId: 9UL,
            worldId: "overworld",
            worldKind: WorldKind.Overworld,
            generatorKind: "procedural",
            worldSeed: Seed,
            frequency: ProceduralWorldGenerator.DefaultFrequency,
            position: position));
        _session.Feedback.Notices.Clear();
    }

    private (int X, int Y) FindHardStone()
    {
        for (int y = 4; y < 400; y++)
        {
            for (int x = 4; x < 400; x++)
            {
                if (_session.ChunkWorld.Props.TryGetPropAt(x, y, out MapProp prop) &&
                    prop.Category == PropCategory.Mineral && prop.Destructibility.HarvestTier >= 2)
                {
                    return (x, y);
                }
            }
        }

        throw new InvalidOperationException("The seed has no hard stone.");
    }

    // Far past a swing's reach: only the harvest key's strike makes the news the hero's.
    private void StandFarOff()
    {
        object avatar = _session.Parts.Core.Avatar;
        PropertyInfo offset = avatar.GetType().GetProperty("VisualOffset")!;
        offset.SetValue(avatar, new Vector2(40f * _session.ChunkWorld.TileSize, 0f));
    }

    private void News() =>
        this.Sink.ApplyMapPropChanged(WorldInboxEvent.ForPropChanged(_x, _y, _full, false, TreeGrowthStage.Mature));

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

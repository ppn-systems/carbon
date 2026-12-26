// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.Configuration.Launch;
using System;
using System.IO;
using System.Numerics;
using System.Reflection;
using System.Threading.Tasks;
using Carbon.Contracts.Common;
using Carbon.Contracts.Entities;
using Carbon.Contracts.Entities.S2C;
using Carbon.Contracts.Maps.S2C;
using Carbon.Contracts.Social;
using Carbon.Contracts.Social.S2C;
using Carbon.Desktop.Networking.Configuration;
using Carbon.Desktop.Networking.Session;
using Carbon.Desktop.Networking.World;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>What the client forgets when its connection is lost, its world changes, or it signs out.</summary>
public sealed class ClientResetTests : IAsyncDisposable
{
    private readonly string _cache = Path.Combine(Path.GetTempPath(), $"carbon-reset-{Guid.NewGuid():N}");
    private readonly MultiplayerSession _client;

    public ClientResetTests() => _client = new MultiplayerSession(new ServerOptions(), new PathOptions { ConfigCacheDirectory = _cache });

    public async ValueTask DisposeAsync()
    {
        await _client.DisposeAsync().ConfigureAwait(false);
        if (Directory.Exists(_cache))
        {
            Directory.Delete(_cache, recursive: true);
        }
    }

    [Fact]
    public void ConnectionLost_DuringDeathAndADuel_ClearsBoth()
    {
        using PlayerDeath death = new();
        using DuelStatus duel = new() { Phase = DuelPhase.Fighting, TimeLeftMs = 60_000U };
        this.Feed("_death", "OnPlayerDeath", death);
        this.Feed("_duels", "OnStatus", duel);
        _client.Death.View.Should().NotBeNull();
        _client.Duels.Current.Should().NotBeNull();

        typeof(MultiplayerSession).GetMethod("OnConnectionLost", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(_client, null);

        _client.Death.View.Should().BeNull();
        _client.Duels.Current.Should().BeNull();
    }

    [Fact]
    public void ZoneTransfer_DuringDeath_EndsTheDeath()
    {
        using PlayerDeath death = new();
        this.Feed("_death", "OnPlayerDeath", death);

        using WorldZoneTransfer home = new()
        {
            PlayerNetworkId = 10UL,
            WorldId = "skyhaven",
            WorldKind = WorldKind.TownHub,
            GeneratorKind = "skyhaven",
            WorldSeed = 50501UL,
            Frequency = 0.02f,
        };
        _client.Feature<WorldJourney>().OnWorldZoneTransfer(home);

        _client.Death.View.Should().BeNull();
    }

    [Fact]
    public async Task Logout_AfterAWarNotice_TheNextSignInStartsWithout()
    {
        using GuildWarStatus won = new() { Phase = GuildWarPhase.Ended, Result = GuildWarResult.Victory, OpponentName = "Wolves", Renown = 20 };
        this.Feed("_guildWars", "OnStatus", won);
        _client.GuildWars.LastNotice.Result.Should().Be(GuildWarResult.Victory);

        await _client.LogoutAsync();

        _client.GuildWars.LastNotice.Should().Be(default);
        _client.GuildWars.Current.Should().BeNull();
    }

    [Fact]
    public void Rejoin_IntoAnotherWorldWithTheSameSeed_BuildsThatWorld()
    {
        _client.Feature<GameConfigSession>().Apply(SyncedStructureCatalogTests.Catalog(1, SyncedStructureCatalogTests.ShippedJson()));
        object avatar = typeof(MultiplayerSession).GetField("_avatar", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(_client)!;
        avatar.GetType().GetProperty("NetworkId")!.SetValue(avatar, 7UL);
        IWorldInboxSink sink = _client;
        WorldInboxEvent first = WorldInboxEvent.ForRejoin(Vector2.Zero, 1337UL, 0.01f, "skyhaven", default, "skyhaven");
        WorldInboxEvent moved = WorldInboxEvent.ForRejoin(Vector2.Zero, 1337UL, 0.01f, "cave_1", WorldKind.Dungeon, "cavern");
        sink.RebuildWorldForRejoin(in first);
        object before = _client.ChunkWorld;

        sink.RebuildWorldForRejoin(in moved);

        _client.ChunkWorld.Should().NotBeSameAs(before);
    }

    private void Feed(string field, string method, object packet)
    {
        object session = typeof(MultiplayerSession).GetField(field, BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(_client)!;
        _ = session.GetType().GetMethod(method)!.Invoke(session, [packet]);
    }
}

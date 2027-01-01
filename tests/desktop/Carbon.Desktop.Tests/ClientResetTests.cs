// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Numerics;
using System.Reflection;
using System.Threading.Tasks;
using Carbon.App.Abstractions.Configuration.Launch;
using Carbon.App.Networking.Configuration;
using Carbon.App.Networking.Core;
using Carbon.App.Networking.Session;
using Carbon.App.Networking.World.Lifecycle;
using Carbon.Contracts.Common.Worlds;
using Carbon.Contracts.Entities.Death.S2C;
using Carbon.Contracts.Entities.Duels;
using Carbon.Contracts.Entities.Duels.S2C;
using Carbon.Contracts.Maps.Travel.S2C;
using Carbon.Contracts.Social.GuildWars;
using Carbon.Contracts.Social.GuildWars.S2C;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>What the client forgets when its connection is lost, its world changes, or it signs out.</summary>
public sealed class ClientResetTests : IAsyncDisposable
{
    private readonly string _cache = Path.Combine(Path.GetTempPath(), $"carbon-reset-{Guid.NewGuid():N}");
    private readonly MultiplayerSession _client;

    public ClientResetTests() => _client = new MultiplayerSession(new ServerOptions(), new PathOptions(TestMachine.NewPlayerFolder(), TestMachine.FindModsFolder) { ConfigCacheDirectory = _cache });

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
        using PlayerDiedEvent death = new();
        using DuelChangedEvent duel = new() { Phase = DuelPhase.Fighting, TimeLeftMs = 60_000U };
        Feed(_client.Parts.Services.Death, "OnPlayerDiedEvent", death);
        Feed(_client.Parts.Services.Duels, "OnStatus", duel);
        _client.Death.View.Should().NotBeNull();
        _client.Duels.Current.Should().NotBeNull();

        typeof(MultiplayerSession).GetMethod("OnConnectionLost", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(_client, null);

        _client.Death.View.Should().BeNull();
        _client.Duels.Current.Should().BeNull();
    }

    [Fact]
    public void ZoneTransfer_DuringDeath_EndsTheDeath()
    {
        using PlayerDiedEvent death = new();
        Feed(_client.Parts.Services.Death, "OnPlayerDiedEvent", death);

        using WorldZoneTransferredEvent home = new()
        {
            PlayerNetworkId = 10UL,
            WorldId = "skyhaven",
            WorldKind = WorldKind.TownHub,
            GeneratorKind = "skyhaven",
            WorldSeed = 50501UL,
            Frequency = 0.02f,
        };
        _client.Feature<WorldJourney>().OnWorldZoneTransferredEvent(home);

        _client.Death.View.Should().BeNull();
    }

    [Fact]
    public async Task Logout_AfterAWarNotice_TheNextSignInStartsWithout()
    {
        using GuildWarChangedEvent won = new() { Phase = GuildWarPhase.Ended, Result = GuildWarResult.Victory, OpponentName = "Wolves", Renown = 20 };
        Feed(_client.Parts.Services.GuildWars, "OnStatus", won);
        _client.GuildWars.LastNotice.Result.Should().Be(GuildWarResult.Victory);

        await _client.LogoutAsync();

        _client.GuildWars.LastNotice.Should().Be(default);
        _client.GuildWars.Current.Should().BeNull();
    }

    [Fact]
    public void Rejoin_IntoAnotherWorldWithTheSameSeed_BuildsThatWorld()
    {
        _client.Feature<GameConfigSession>().Apply(SyncedStructureCatalogTests.Catalog(1, SyncedStructureCatalogTests.ShippedJson()));
        object avatar = _client.Parts.Core.Avatar;
        avatar.GetType().GetProperty("NetworkId")!.SetValue(avatar, 7UL);
        IWorldInboxSink sink = _client.Parts.Scene.Inbox;
        WorldInboxEvent first = WorldInboxEvent.ForRejoin(Vector2.Zero, 1337UL, 0.01f, "skyhaven", default, "skyhaven");
        WorldInboxEvent moved = WorldInboxEvent.ForRejoin(Vector2.Zero, 1337UL, 0.01f, "cave_1", WorldKind.Dungeon, "cavern");
        sink.RebuildWorldForRejoin(in first);
        object before = _client.ChunkWorld;

        sink.RebuildWorldForRejoin(in moved);

        _client.ChunkWorld.Should().NotBeSameAs(before);
    }

    private static void Feed(object session, string method, object packet) =>
        _ = session.GetType().GetMethod(method)!.Invoke(session, [packet]);
}

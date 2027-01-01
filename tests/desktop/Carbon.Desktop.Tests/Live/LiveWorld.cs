// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Numerics;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence.Identity;
using Carbon.App.Abstractions.Configuration.Launch;
using Carbon.App.Networking.Session;
using Carbon.Application.World;
using Carbon.Contracts.Common.Characters;
using Carbon.Contracts.Maps.Building;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Economy;
using Carbon.Items.Containers;
using Carbon.Progression.Characters;
using Carbon.Testing;
using FluentAssertions;

namespace Carbon.Desktop.Tests.Live;

/// <summary>What a hero's stored character holds before it enters.</summary>
internal sealed record HeroSeed
{
    /// <summary>Gets the world the hero is saved in.</summary>
    public string WorldId { get; init; } = LiveWorld.Skyhaven;

    /// <summary>Gets the tile the hero stands on.</summary>
    public (int X, int Y) Tile { get; init; }

    public long Gold { get; init; }

    public long Diamonds { get; init; }

    /// <summary>Gets the health the hero is saved with; <see langword="null"/> keeps what a new one has.</summary>
    public float? Health { get; init; }

    /// <summary>Gets what the stored character is besides what every new one is, such as a creative one.</summary>
    public CharacterTraits Traits { get; init; }

    /// <summary>Gets the day the hero's one life ended on; 0 for one that lives.</summary>
    public int LifeEndedOnDay { get; init; }

    public Action<InventoryContainer>? Bag { get; init; }
}

/// <summary>
/// A <see cref="LiveServer"/> with real clients entered into it, which a scenario drives frame by frame. Waits are on
/// conditions, never on a fixed time.
/// </summary>
internal sealed class LiveWorld : IAsyncDisposable
{
    public const string Skyhaven = "skyhaven";
    public const string Overworld = "overworld";
    public const float TileSize = LiveServer.TileSize;

    // The CI step of the live scenarios has three minutes for all of them.
    // The clock of every client's reconnect waits: it moves by the frames the clients run.
    private readonly ManualClock _clientClock = new();
    private static readonly TimeSpan s_askAgain = TimeSpan.FromMilliseconds(500);

    private readonly List<LiveHeroClient> _heroes = [];
    private readonly List<LiveHeroClient> _devices = [];
    private readonly LiveServer _server;

    private LiveWorld(LiveServer server) => _server = server;

    /// <summary>Gets or sets how long <see cref="UntilAsync"/> waits when it is not said.</summary>
    public TimeSpan Limit { get; set; } = TimeSpan.FromSeconds(10);

    public WorldDirectory Worlds => _server.Worlds;

    public GameEconomy Economy => _server.Economy;

    public CarbonDatabase Database => _server.Database;

    public static async Task<LiveWorld> StartAsync()
    {
        // Here and not in LiveServer: a test that brings limits of its own starts the server alone.
        RequestLimits.ApplyTheHosts();
        return new(await LiveServer.StartAsync().ConfigureAwait(true));
    }

    public LiveServer Server => _server;

    public AuthoritativeWorld World(string worldId)
    {
        foreach (AuthoritativeWorld world in this.Worlds.Worlds)
        {
            if (world.WorldId == worldId)
            {
                return world;
            }
        }

        throw new ArgumentException($"no world '{worldId}'", nameof(worldId));
    }

    public ulong ConnectionOf(LiveHeroClient hero) => _server.ConnectionOf(hero.Name);

    public uint Item(string code) => this.Economy.Items.ResolveId(code);

    /// <summary>Gets the tile a new arrival of a world stands on.</summary>
    public (int X, int Y) SpawnTile(string worldId)
    {
        Vector2 spawn = this.World(worldId).DefaultSpawnWorldPosition;
        return ((int)MathF.Floor(spawn.X / TileSize), (int)MathF.Floor(spawn.Y / TileSize));
    }

    /// <summary>Puts a structure in a world, owned by nobody.</summary>
    public void Place(string worldId, int tileX, int tileY, StructureKind kind) =>
        this.World(worldId).Chunks.Buildings.ForcePlaceStructure(tileX, tileY, kind);

    /// <summary>Registers an account, creates its character, seeds the stored row and enters the world.</summary>
    /// <param name="name">The character's name.</param>
    /// <param name="seed">What the stored character holds.</param>
    /// <param name="through">The port of a relay the client goes through; <see langword="null"/> goes straight to the server.</param>
    public async Task<LiveHeroClient> JoinAsync(string name, HeroSeed seed, ushort? through = null)
    {
        string account = $"account{_heroes.Count}";
        // Listed before it enters, so disposing the world disposes its client whatever happens next.
        ushort port = through ?? _server.TcpPort;
        LiveHeroClient hero = new(name, this.NewClient(name, port));
        _heroes.Add(hero);
        MultiplayerSession client = hero.Client;
        if (through is ushort relayPort)
        {
            // The server's ticket names its own port, past the relay.
            client.Connection.DatagramPortForTesting = relayPort;
        }

        Guid id = await LiveHeroClient.CreateCharacterAsync(client, port, account, name).ConfigureAwait(true);
        CharacterRecord record = (await _server.Characters.FindByIdAsync(id).ConfigureAwait(true))!;
        InventoryContainer bag = new(PlayerInventoryLayout.TotalCapacity);
        seed.Bag?.Invoke(bag);
        await _server.Characters.SaveBatchAsync([record with
        {
            // Strong enough that nothing wandering by can end a scenario.
            Power = 1_000_000_000UL,
            Gold = seed.Gold,
            Diamonds = seed.Diamonds,
            CurrentHealth = seed.Health ?? record.CurrentHealth,
            Flags = record.Flags | seed.Traits,
            LifeEndedOnDay = seed.LifeEndedOnDay,
            WorldId = seed.WorldId,
            PositionX = (seed.Tile.X + 0.5f) * TileSize,
            PositionY = (seed.Tile.Y + 0.5f) * TileSize,
            InventoryBlob = InventoryBinaryCodec.Serialize(bag),
            ProgressionBlob = CharacterProgressionBinaryCodec.Serialize(new CharacterProgressionState()),
        }]).ConfigureAwait(true);

        (bool entered, string message) = await client.EnterWorldAsync(id).ConfigureAwait(true);
        entered.Should().BeTrue(message);
        client.Bag.SelectHotbarSlot(0);
        await this.UntilAsync(() => client.IsReady && client.TryGetChunkWorld() is not null, $"{name} is in the world").ConfigureAwait(true);
        return hero;
    }

    /// <summary>Signs a second client in to the account of the hero that joined <paramref name="index"/>th; it enters no world.</summary>
    public async Task<MultiplayerSession> SignInAgainAsync(int index)
    {
        LiveHeroClient device = new(_heroes[index].Name, this.NewClient(_heroes[index].Name, _server.TcpPort));
        (await device.Client.LoginAsync("127.0.0.1", _server.TcpPort, $"account{index}", "password123").ConfigureAwait(true))
            .Succeeded.Should().BeTrue();
        _devices.Add(device);
        return device.Client;
    }

    /// <summary>Signs in to the account of the hero that joined <paramref name="index"/>th and enters as that hero.</summary>
    public async Task<LiveHeroClient> EnterAgainAsync(int index)
    {
        MultiplayerSession client = await this.SignInAgainAsync(index).ConfigureAwait(true);
        LiveHeroClient device = _devices[^1];
        Guid id = (await client.ListCharactersAsync().ConfigureAwait(true))[0].CharacterId;
        (bool entered, string message) = await client.EnterWorldAsync(id).ConfigureAwait(true);
        entered.Should().BeTrue(message);
        _ = _devices.Remove(device);
        _heroes.Add(device);
        await this.UntilAsync(() => client.IsReady && client.TryGetChunkWorld() is not null, $"{device.Name} is in the world").ConfigureAwait(true);
        return device;
    }

    /// <summary>Runs server ticks and client frames until <paramref name="until"/> holds, at least one of them; fails after <paramref name="limit"/>.</summary>
    /// <param name="until">The condition.</param>
    /// <param name="expected">What the failure says was expected.</param>
    /// <param name="ask">Sends a query again, at the start and then every half second, for an answer the server only gives when asked.</param>
    /// <param name="limit">How long to wait; <see cref="Limit"/> when not said.</param>
    public async Task UntilAsync(Func<bool> until, string expected, Action? ask = null, TimeSpan? limit = null)
    {
        Stopwatch? asked = null;
        async Task AskAndRunFrameAsync()
        {
            if (ask is not null && (asked is null || asked.Elapsed >= s_askAgain))
            {
                ask();
                asked = Stopwatch.StartNew();
            }

            await this.FrameAsync().ConfigureAwait(true);
        }

        await AskAndRunFrameAsync().ConfigureAwait(true);
        await Eventually.UntilAsync(until, expected, AskAndRunFrameAsync, pauseMilliseconds: 0, limit ?? this.Limit).ConfigureAwait(true);
    }

    /// <summary>Fails unless every one of <paramref name="packets"/> reached a handler of this server.</summary>
    /// <remarks>The guard <c>LiveTestRulesTests</c> reads these calls.</remarks>
    public void ShouldHaveSent(params Type[] packets)
    {
        foreach (Type packet in packets)
        {
            _server.Sent.Contains(packet).Should().BeTrue($"the scenario claims to send {packet.Name}");
        }
    }

    public async ValueTask DisposeAsync()
    {
        foreach (LiveHeroClient hero in _heroes)
        {
            await hero.DisposeAsync().ConfigureAwait(true);
        }

        foreach (LiveHeroClient device in _devices)
        {
            await device.DisposeAsync().ConfigureAwait(true);
        }

        await _server.DisposeAsync().ConfigureAwait(true);
    }

    private MultiplayerSession NewClient(string name, ushort port) =>
        new(new ServerOptions { ServerHost = "127.0.0.1", ServerTcpPort = port, CharacterName = name }, TestMachine.Paths(), _clientClock);

    private async Task FrameAsync()
    {
        _clientClock.Advance(TimeSpan.FromSeconds(1.0 / 30.0));
        foreach (LiveHeroClient hero in _heroes)
        {
            hero.Client.Update(1.0 / 30.0, Vector2.Zero, sprint: false);
        }

        await _server.StepAsync().ConfigureAwait(true);
        await Task.Delay(5).ConfigureAwait(true);
        foreach (LiveHeroClient hero in _heroes)
        {
            hero.Drain();
        }
    }
}

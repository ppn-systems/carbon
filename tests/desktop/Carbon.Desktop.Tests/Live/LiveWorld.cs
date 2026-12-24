// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Numerics;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Application.Auction;
using Carbon.Application.Chat;
using Carbon.Application.Identity;
using Carbon.Application.Mail;
using Carbon.Application.Parties;
using Carbon.Application.Social;
using Carbon.Application.World;
using Carbon.Contracts.Identity;
using Carbon.Creatures;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Networking.Session;
using Carbon.Economy;
using Carbon.Host;
using Carbon.Host.Configuration;
using Carbon.Host.Networking;
using Carbon.Infrastructure.Config;
using Carbon.Infrastructure.Configuration;
using Carbon.Infrastructure.Persistence;
using Carbon.Infrastructure.Security;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Serialization;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Worlds;
using Carbon.Progression.Characters;
using Carbon.Progression.Serialization;
using FluentAssertions;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging.Abstractions;
using Nalix.Hosting;

namespace Carbon.Desktop.Tests.Live;

/// <summary>What a hero's stored character holds before it enters.</summary>
internal sealed record HeroSeed
{
    /// <summary>Gets the world the hero is saved in.</summary>
    public string WorldId { get; init; } = LiveWorld.Skyhaven;

    /// <summary>Gets the tile the hero stands on.</summary>
    public (int X, int Y) Tile { get; init; }

    public long Gold { get; init; }

    public Action<InventoryContainer>? Bag { get; init; }
}

/// <summary>
/// The whole server as <c>Carbon.Host</c> composes it (worlds, chat, friends and guilds, parties, mail, auction) on a
/// loopback port, with real clients entered into it. Waits are on conditions, never on a fixed time.
/// </summary>
internal sealed class LiveWorld : IAsyncDisposable
{
    public const string Skyhaven = "skyhaven";
    public const string Overworld = "overworld";
    public const float TileSize = 32f;

    private static readonly TimeSpan s_limit = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan s_askAgain = TimeSpan.FromMilliseconds(500);

    private readonly List<LiveHeroClient> _heroes = [];
    private readonly SentPackets _sent = new();
    private readonly string _dbPath = Path.Combine(Path.GetTempPath(), $"carbon-live-{Guid.NewGuid():N}.db");
    private PersistenceStores _stores = null!;
    private AuthService _auth = null!;
    private SocialService _social = null!;
    private NetworkApplication _app = null!;
    private ushort _tcpPort;

    private LiveWorld()
    {
    }

    public WorldDirectory Worlds { get; private set; } = null!;

    public GameEconomy Economy { get; private set; } = null!;

    public static async Task<LiveWorld> StartAsync()
    {
        LiveWorld live = new();
        await live.BuildAsync().ConfigureAwait(true);
        return live;
    }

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
    public async Task<LiveHeroClient> JoinAsync(string name, HeroSeed seed)
    {
        string account = $"account{_heroes.Count}";
        // Listed before it enters, so disposing the world disposes its client whatever happens next.
        LiveHeroClient hero = new(name, this.NewClient(name));
        _heroes.Add(hero);
        MultiplayerSession client = hero.Client;
        Guid id = await CreateCharacterAsync(client, _tcpPort, account, name).ConfigureAwait(true);
        CharacterRecord record = (await _stores.Characters.FindByIdAsync(id).ConfigureAwait(true))!;
        InventoryContainer bag = new(PlayerInventoryLayout.TotalCapacity);
        seed.Bag?.Invoke(bag);
        await _stores.Characters.SaveBatchAsync([record with
        {
            // Strong enough that nothing wandering by can end a scenario.
            Power = 1_000_000_000UL,
            Gold = seed.Gold,
            WorldId = seed.WorldId,
            PositionX = (seed.Tile.X + 0.5f) * TileSize,
            PositionY = (seed.Tile.Y + 0.5f) * TileSize,
            InventoryBlob = InventoryBinaryCodec.Serialize(bag),
            ProgressionBlob = CharacterProgressionBinaryCodec.Serialize(new CharacterProgressionState()),
        }]).ConfigureAwait(true);

        (bool entered, string message) = await client.EnterWorldAsync(id).ConfigureAwait(true);
        entered.Should().BeTrue(message);
        client.SelectHotbarSlot(0);
        await this.UntilAsync(() => client.IsReady && client.TryGetChunkWorld() is not null, $"{name} is in the world").ConfigureAwait(true);
        return hero;
    }

    /// <summary>Registers an account and creates its one character.</summary>
    public static async Task<Guid> CreateCharacterAsync(MultiplayerSession client, ushort port, string account, string name)
    {
        (await client.RegisterAsync("127.0.0.1", port, account, "password123").ConfigureAwait(true)).Succeeded.Should().BeTrue();
        (bool created, string message) = await client.CreateCharacterAsync(name, new CharacterLook(1, 0, [0, 0, 0, 0])).ConfigureAwait(true);
        created.Should().BeTrue(message);
        return (await client.ListCharactersAsync().ConfigureAwait(true))[0].CharacterId;
    }

    /// <summary>Runs server ticks and client frames until <paramref name="until"/> holds; fails after 10 seconds.</summary>
    /// <param name="until">The condition.</param>
    /// <param name="expected">What the failure says was expected.</param>
    /// <param name="ask">Sends a query again, at the start and then every half second, for an answer the server only gives when asked.</param>
    public async Task UntilAsync(Func<bool> until, string expected, Action? ask = null)
    {
        Stopwatch clock = Stopwatch.StartNew();
        TimeSpan nextAsk = TimeSpan.Zero;
        while (true)
        {
            if (ask is not null && clock.Elapsed >= nextAsk)
            {
                ask();
                nextAsk = clock.Elapsed + s_askAgain;
            }

            await this.FrameAsync().ConfigureAwait(true);
            if (until())
            {
                return;
            }

            (clock.Elapsed < s_limit).Should().BeTrue($"within {s_limit.TotalSeconds:0} s: {expected}");
        }
    }

    /// <summary>Fails unless every one of <paramref name="packets"/> reached a handler of this server.</summary>
    /// <remarks>The guard <c>LiveOpcodeCoverageTests</c> reads these calls.</remarks>
    public void ShouldHaveSent(params Type[] packets)
    {
        foreach (Type packet in packets)
        {
            _sent.Contains(packet).Should().BeTrue($"the scenario claims to send {packet.Name}");
        }
    }

    public async ValueTask DisposeAsync()
    {
        foreach (LiveHeroClient hero in _heroes)
        {
            await hero.DisposeAsync().ConfigureAwait(true);
        }

        await _app.DeactivateAsync(CancellationToken.None).ConfigureAwait(true);
        await _app.DisposeAsync().ConfigureAwait(true);
        await _social.FlushAllAsync().ConfigureAwait(true);
        _social.Dispose();
        _auth.Dispose();
        _stores.Dispose();
        SqliteConnection.ClearAllPools();
        if (File.Exists(_dbPath))
        {
            File.Delete(_dbPath);
        }
    }

    internal static ushort FreeTcpPort()
    {
        using TcpListener listener = new(IPAddress.Loopback, 0);
        listener.Start();
        return (ushort)((IPEndPoint)listener.LocalEndpoint).Port;
    }

    internal static ushort FreeUdpPort()
    {
        using UdpClient udp = new(new IPEndPoint(IPAddress.Loopback, 0));
        return (ushort)((IPEndPoint)udp.Client.LocalEndPoint!).Port;
    }

    private MultiplayerSession NewClient(string name) => new(new DesktopOptions { ServerHost = "127.0.0.1", ServerTcpPort = _tcpPort, CharacterName = name });

    private async Task FrameAsync()
    {
        foreach (LiveHeroClient hero in _heroes)
        {
            hero.Client.Update(1.0 / 30.0, Vector2.Zero, sprint: false);
        }

        this.Worlds.StepFixedTick();
        await _social.FlushAsync().ConfigureAwait(true);
        await Task.Delay(5).ConfigureAwait(true);
        foreach (LiveHeroClient hero in _heroes)
        {
            hero.Drain();
        }
    }

    private async Task BuildAsync()
    {
        _stores = PersistenceStoreFactory.Create(DatabaseProvider.Sqlite, $"Data Source={_dbPath}");
        await _stores.Schema.EnsureAsync().ConfigureAwait(true);
        SessionTransportRegistry transports = new();
        WorldOutboundSink sink = new(transports, NullLogger<WorldOutboundSink>.Instance);
        _tcpPort = FreeTcpPort();
        HostRuntimeOptions options = new()
        {
            WorldSeed = 1337UL,
            TileSize = TileSize,
            Frequency = 0.0008f,
            TickRate = 30,
            WebSocketPort = 0,
            TcpPort = _tcpPort,
            UdpPort = FreeUdpPort(),
        };
        string configDir = GameEconomy.FindConfigDirectory(AppContext.BaseDirectory)!;
        GameConfigStore config = GameConfigStore.Load(configDir, Carbon.Host.Program.ServerOnlyDocuments);
        ServerGameConfig data = ServerGameConfig.Load(config.Catalog);
        this.Economy = data.Economy;
        // No wandering monsters: a scenario is about what two players see, and one beside a hero takes their actions.
        CreatureContent creatures = data.Creatures;
        creatures.Spawning.PlayerBudget = 0;
        WorldTemplateCatalog templates = WorldTemplateCatalog.LoadFromFileOrEmbedded(Path.Combine(configDir, "worlds.json"));
        this.Worlds = new WorldDirectory(templates, template => new AuthoritativeWorldDependencies
        {
            WorldId = template.WorldId,
            WorldKind = template.WorldKind,
            GeneratorKind = template.GeneratorKind,
            WorldSeed = template.WorldSeed,
            TileSize = TileSize,
            Frequency = template.Frequency,
            TickRate = options.TickRate,
            ChunkDeltaStore = _stores.ChunkDeltas,
            CharacterStore = _stores.Characters,
            OutboundSink = sink,
            NeedsConfig = data.Needs,
            FoodCatalog = data.Food,
            Economy = data.Economy,
            StructureCatalog = ServerGameConfig.LoadStructures(config.Catalog),
            Creatures = creatures,
            Progression = data.Progression,
            TraderStock = _stores.TraderStocks,
            BuildPermissions = _stores.BuildPermissions,
            StatusEffects = data.StatusEffects,
            Stamina = data.Stamina,
            BountyStore = _stores.Bounties,
            CodexStore = _stores.Codex,
            Skills = data.Skills,
            Npcs = data.Npcs,
            Weather = data.Weather,
            Quests = data.Quests,
        });

        ChatRules chatRules = ChatRules.LoadFromFileOrDefault(Path.Combine(configDir, "chat.json"));
        ChatService chat = new(chatRules, sink, this.Worlds, _stores.ChatModeration, () => this.Worlds.CurrentTick, fees: this.Worlds);
        _social = new SocialService(
            new SocialRules(),
            sink,
            chat,
            new ChatProfanityMask(chatRules.MaskedWords),
            _stores.Social,
            () => this.Worlds.DefaultWorld.GuildCreateGold,
            blocks: chat,
            gold: this.Worlds,
            vault: _stores.GuildVault,
            vaultWorld: this.Worlds,
            vaultConfig: () => this.Worlds.DefaultWorld.GuildConfig);
        PartyService party = new(new PartyRules(), sink, chat, blocks: chat);
        this.Worlds.AttachParties(party);
        AuctionService auction = new(_stores.Auction, this.Worlds, sink, () => this.Worlds.DefaultWorld.AuctionTerms, NullLogger.Instance);
        MailService mail = new(
            _stores.Mail,
            this.Worlds,
            sink,
            _stores.ChatModeration,
            chatRules.MaskedWords,
            () => this.Worlds.DefaultWorld.MailTerms,
            name => chat.TryFindOnlinePlayer(name, out Carbon.Abstractions.Commands.OnlinePlayerEntry found) ? found.ConnectionId : 0UL,
            NullLogger.Instance);
        this.Worlds.Notices = chat;
        chat.GuildChannel = _social;
        chat.Parties = party;
        this.Worlds.Presence = new PlayerPresenceFanout(chat, _social, party);
        await this.Worlds.InitializeAllFromStoreAsync().ConfigureAwait(true);

        _auth = new AuthService(_stores.Accounts, _stores.Characters, new Pbkdf2PasswordHasher());
        _app = Startup.Build(
            options, _auth, this.Worlds, transports, NullLogger.Instance, config,
            chat: chat, social: _social, commandRoster: chat, auction: auction, party: party, mail: mail, probe: _sent);
        await _app.ActivateAsync(CancellationToken.None).ConfigureAwait(true);
    }
}

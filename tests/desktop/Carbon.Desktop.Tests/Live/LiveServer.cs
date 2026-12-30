// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Abstractions.World.Sinks;
using Carbon.Application.World.Core;
using Carbon.Simulation.Clock;
using System;
using System.IO;
using System.Net;
using System.Net.Sockets;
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
using Carbon.Application.World.Hosting;
using Carbon.Application.World.Entropy;
using Carbon.Application.World.Bounties;
using Carbon.Creatures;
using Carbon.Economy;
using Carbon.Host.Composition;
using Carbon.Host.Configuration;
using Carbon.Host.Networking;
using Carbon.Host.Networking.Sinks;
using Carbon.Host.Configuration;
using Carbon.Host.Configuration.Reload;
using Carbon.Host.Configuration.Snapshots;
using Carbon.Host.Launch;
using Carbon.Infrastructure.Persistence;
using Carbon.Host.Security;
using Carbon.Maps.Worlds;
using Carbon.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging.Abstractions;
using Nalix.Abstractions.Networking;
using Nalix.Hosting;
using Carbon.Host.Tests;

namespace Carbon.Desktop.Tests.Live;

/// <summary>
/// The server as <c>Carbon.Host</c> composes it for two players (worlds, chat, friends and guilds, parties, mail,
/// auction, password change), listening on a loopback port over a temporary database.
/// </summary>
internal sealed class LiveServer : IAsyncDisposable
{
    public const float TileSize = 32f;

    // An hour of ticks: the world boss turns up 90 minutes after the clock's start.
    internal const ulong ClockTicks = 60UL * 60UL * 30UL;

    private readonly string _dbPath = Path.Combine(Path.GetTempPath(), $"carbon-live-{Guid.NewGuid():N}.db");
    private PersistenceStores _stores = null!;
    private TestAccounts _auth = null!;
    private SocialParts _social = null!;
    private NetworkApplication _app = null!;
    private ChatRoster _roster = null!;
    private readonly SessionTransportRegistry _transports = new();
    private ICharacterStore _characters = null!;

    private LiveServer()
    {
    }

    public WorldDirectory Worlds { get; private set; } = null!;

    public GameEconomy Economy { get; private set; } = null!;

    public ICharacterStore Characters => _characters;

    /// <summary>Closes every connection from the server's side, as a lost line does.</summary>
    public void DropConnections()
    {
        foreach (IConnection connection in _transports.ResolveHub()!.ListConnections())
        {
            _transports.DisconnectSession(_transports.ResolveLogicalConnectionId(connection), "test_drop");
        }
    }

    public int ConnectionCount => _transports.ResolveHub()!.ListConnections().Count;

    public ushort TcpPort { get; private set; }

    public ushort UdpPort { get; private set; }

    /// <summary>Gets the connection of the online hero named <paramref name="name"/>.</summary>
    public ulong ConnectionOf(string name) =>
        _roster.TryFindOnlinePlayer(name, out Carbon.Abstractions.Commands.OnlinePlayerEntry found)
            ? found.ConnectionId
            : throw new InvalidOperationException($"{name} is not online");

    /// <summary>Gets the packets that reached a handler.</summary>
    public SentPackets Sent { get; } = new();

    /// <summary>Starts the server; <paramref name="characters"/> may stand in front of the character store.</summary>
    public static async Task<LiveServer> StartAsync(Func<ICharacterStore, ICharacterStore>? characters = null)
    {
        LiveServer server = new();
        await server.BuildAsync(characters).ConfigureAwait(true);
        return server;
    }

    /// <summary>Runs one world tick and writes what it queued.</summary>
    public async Task StepAsync()
    {
        this.Worlds.StepFixedTick();
        await _social.Flushing.FlushAsync().ConfigureAwait(true);
    }

    public async ValueTask DisposeAsync()
    {
        await _app.DeactivateAsync(CancellationToken.None).ConfigureAwait(true);
        await _app.DisposeAsync().ConfigureAwait(true);
        await _social.Flushing.FlushAllAsync(TimeSpan.FromSeconds(10)).ConfigureAwait(true);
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

    private async Task BuildAsync(Func<ICharacterStore, ICharacterStore>? characters)
    {
        _stores = PersistenceStoreFactory.Create(DatabaseProvider.Sqlite, $"Data Source={_dbPath}");
        await _stores.Schema.EnsureAsync().ConfigureAwait(true);
        _characters = characters?.Invoke(_stores.Characters) ?? _stores.Characters;
        SessionTransportRegistry transports = _transports;
        StreamSender sender = new(transports, NullLogger<StreamSender>.Instance);
        WorldSinks sinks = global::Carbon.Host.Composition.WireStep.CreateSinks(sender, NullLogger.Instance);
        this.TcpPort = FreeTcpPort();
        this.UdpPort = FreeUdpPort();
        ListenerSettings listeners = new()
        {
            WebSocketPort = 0,
            TcpPort = this.TcpPort,
            UdpPort = this.UdpPort,
        };
        string configDir = GameEconomy.FindConfigDirectory(AppContext.BaseDirectory)!;
        GameConfigStore config = GameConfigStore.Load(configDir, Carbon.Host.Composition.ContentStep.ServerOnlyDocuments);
        ServerGameConfig data = ServerGameConfig.Load(config.Catalog);
        this.Economy = data.Economy;
        // No wandering monsters: a scenario is about what two players see, and one beside a hero takes their actions.
        CreatureContent loaded = data.Creatures;
        CreatureContent creatures = loaded with { Spawning = loaded.Spawning with { PlayerBudget = 0 } };
        WorldTemplateCatalog templates = WorldTemplateCatalogLoader.Load(config.Catalog);
        ChatRules chatRules = ChatRulesLoader.Load(config.Catalog);
        ChatProfanityMask nameMask = new(chatRules.MaskedWords);
        SharedWorldState shared = new(_stores.Tower, new SharedBounties(
            _stores.Bounties, GameplayEntropy.CreateEphemeral(FixedTickClock.WorldTickRate), creatures, data.Economy.Items));
        this.Worlds = new WorldDirectory(templates, template => TestWorld.Dependencies(template, sinks) with
        {
            TileSize = TileSize,
            TickRate = FixedTickClock.WorldTickRate,
            ChunkDeltaStore = _stores.ChunkDeltas,
            CharacterStore = _characters,
            WorldRows = new InMemoryWorldRowsStore(characters: _characters, chunks: _stores.ChunkDeltas),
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
            Shared = shared,
            RiftStore = _stores.Rift,
            CodexStore = _stores.Codex,
            Skills = data.Skills,
            Npcs = data.Npcs,
            Weather = data.Weather,
            Quests = data.Quests,
            NameMask = nameMask,
            ClosedArrivalGround = () => true,
            // 12:30 and moving with the ticks: the countdowns of a scenario end, and no world event falls into it.
            Time = new TickClock(ManualClock.DefaultStart, FixedTickClock.WorldTickRate, () => this.Worlds?.CurrentTick ?? 0UL, ClockTicks),
        });

        ChatParts chat = new(chatRules, sinks.Chat, _stores.ChatModeration, fees: this.Worlds.SendersChat);
        _roster = chat.Roster;
        _social = new SocialParts(
            new SocialRules(),
            new SocialOutboundSink(sender),
            chat.Notices,
            nameMask,
            _stores.Social,
            () => this.Worlds.DefaultWorld.Features.Tables.Guild.CreateGold,
            blocks: chat.BlockLists,
            gold: this.Worlds.SendersChat,
            vault: _stores.GuildVault,
            vaultWorld: this.Worlds.VaultSteps,
            vaultConfig: () => this.Worlds.DefaultWorld.Features.Tables.Guild);
        PartyParts party = new(
            new PartyRules(), new PartyOutboundSink(sender), chat.Notices, connectionId => this.Worlds.ResolveForConnection(connectionId).WorldId, chat.BlockLists);
        this.Worlds.Shared.JoinParties(party.Roster, party.Heartbeat);
        AuctionService auction = new(_stores.Auction, this.Worlds.AuctionSteps, new AuctionOutboundSink(sender), () => this.Worlds.DefaultWorld.Features.Tables.AuctionTerms, NullLogger.Instance);
        MailService mail = new(
            _stores.Mail,
            this.Worlds.MailSteps,
            new MailPost(
                new MailOutboundSink(sender),
                name => chat.Roster.TryFindOnlinePlayer(name, out Carbon.Abstractions.Commands.OnlinePlayerEntry found) ? found.ConnectionId : 0UL),
            new MailChatRules(chat.Moderation, chatRules.MaskedWords),
            () => this.Worlds.DefaultWorld.Features.Tables.MailTerms,
            NullLogger.Instance);
        this.Worlds.Shared.SystemMail.Set(mail.Letters);
        this.Worlds.Shared.Notices.Set(chat.Notices);
        this.Worlds.Shared.BlockList.Set(chat.BlockLists);
        ChatRouter chatRouter = chat.Router(this.Worlds.SendersChat, _social.GuildChannel, party.Roster);
        this.Worlds.Shared.Presence.Set(new PlayerPresenceFanout(chat.Presence, _social.Presence, party.Presence));
        await this.Worlds.InitializeAllFromStoreAsync().ConfigureAwait(true);

        Pbkdf2PasswordHasher hasher = new();
        _auth = new TestAccounts(_stores.Accounts, _characters, hasher, rememberTokens: _stores.RememberTokens);
        PasswordChangeService passwords = _auth.PasswordChange(transports);
        _app = new TestHostNetwork(listeners, _auth.Services, this.Worlds, transports) { Config = config, Chat = new ChatRequestPorts(chatRouter, chat.BlockLists, chat.Answers), Social = _social.Requests, Roster = chat.Roster, Auction = auction, Party = party.Service, PartyPings = party.Pings, Mail = mail, Passwords = passwords, Probe = this.Sent }.Build();
        await _app.ActivateAsync(CancellationToken.None).ConfigureAwait(true);
    }
}

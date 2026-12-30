// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Auction;
using Carbon.Abstractions.Mail;
using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.Security;
using Carbon.Abstractions.Social;
using Carbon.Application.Auction;
using Carbon.Application.Chat;
using Carbon.Application.Mail;
using Carbon.Application.Social;
using Carbon.Application.World;
using Carbon.Application.World.Core;
using Carbon.Application.World.Players;
using Carbon.Economy;
using Carbon.Economy.Auction;
using Carbon.Economy.Vault;
using Carbon.Host.Tests.Fakes;
using Carbon.Items.Containers;
using Carbon.Testing;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;

namespace Carbon.Host.Tests.ScriptedRun;

/// <summary>
/// One server on one database with the three features that hand goods over: auction house, mail and guild vault, each
/// store behind a gate that holds a commit back or loses its answer. What every step leaves behind is added up, and no
/// step may change the sum.
/// </summary>
internal sealed class HandoverWorld : IDisposable
{
    public static readonly Vector2 House = ScriptStage.Centre(AuctionSite.TileX, AuctionSite.TileY + 1);
    public static readonly Vector2 Box = ScriptStage.Centre(-5, 3);

    private readonly TranscriptSink _text;
    private readonly ServiceTranscriptSink _services;
    private readonly ScriptCast _cast;
    private readonly ScriptNotices _notices;
    private readonly Dictionary<string, ulong> _online = new(StringComparer.OrdinalIgnoreCase);
    private SocialParts? _social;
    private List<string> _held = [];
    private ulong _connections = 1500UL;

    private HandoverWorld(TranscriptSink text, ManualClock clock, GameEconomy economy, TestDatabase database, CarbonDatabase stores, ScriptCast cast)
    {
        _text = text;
        _services = new ServiceTranscriptSink(text);
        _notices = new ScriptNotices(_services);
        _cast = cast;
        this.Clock = clock;
        this.Economy = economy;
        this.Database = database;
        this.Stores = stores;
        this.Goods = new GoodsCount(database, stores, clock);
    }

    public ManualClock Clock { get; }

    public GameEconomy Economy { get; }

    public TestDatabase Database { get; }

    public CarbonDatabase Stores { get; }

    public GoodsCount Goods { get; }

    public WorldDirectory Directory { get; private set; } = null!;

    public ScriptStage Stage { get; private set; } = null!;

    public AuctionService Auction { get; private set; } = null!;

    public MailService Mail { get; private set; } = null!;

    public SocialParts Social => _social!;

    private TaskCompletionSource? _commitEntered;
    private TaskCompletionSource? _commitRelease;

    public (Task Entered, TaskCompletionSource Release) HoldNextCommit()
    {
        _commitEntered = new(TaskCreationOptions.RunContinuationsAsynchronously);
        _commitRelease = new(TaskCreationOptions.RunContinuationsAsynchronously);
        return (_commitEntered.Task, _commitRelease);
    }

    public AuthoritativeWorld Town
    {
        get
        {
            _ = this.Directory.TryGetWorld("skyhaven", out AuthoritativeWorld? town);
            return town!;
        }
    }

    /// <summary>Starts a server on <paramref name="database"/>; the next one shares its cast and clock.</summary>
    public static async Task<HandoverWorld> CreateAsync(
        TranscriptSink text, ManualClock clock, GameEconomy economy, TestDatabase database, ScriptCast cast, HandoverWorld? previous = null)
    {
        CarbonDatabase stores = database.Open();
        HandoverWorld world = new(text, clock, economy, database, stores, cast);
        if (previous is not null)
        {
            world.Goods.CarryOver(previous.Goods);
            world._connections = previous._connections;
        }

        await world.StartAsync().ConfigureAwait(false);
        return world;
    }

    public void Dispose()
    {
        _social?.Dispose();
        this.Stores.Dispose();
    }

    /// <summary>A name no other character of this database has.</summary>
    public string NextName(string prefix) => $"{prefix}{_connections + 1UL}";

    public uint Id(string code) => _cast.Id(code);

    public ItemSlot Item(string code, int count = 1) => _cast.Item(code, count);

    public void Note(string label, params object?[] values) => _text.Note(label, values);

    public int TextLength => _text.Length;

    public string TextFrom(int from) => _text.TextFrom(from);

    /// <summary>A new character in the town, on a connection of its own.</summary>
    public async Task<(ulong Connection, CharacterRecord Record)> JoinAsync(
        string name, Vector2 at, long gold, params (int Slot, ItemSlot Item)[] bag)
    {
        ulong connection = ++_connections;
        CharacterRecord record = _cast.Character(name, "skyhaven", at, gold, bag);
        (await this.Stores.Accounts.TryCreateAsync(
            new AccountRecord(record.AccountId, name, name, new PasswordVerifier(string.Empty), this.Clock.Now, false))
            .ConfigureAwait(false)).Should().BeTrue();
        (await this.Stores.Characters.TryCreateAsync(record).ConfigureAwait(false)).Should().BeTrue();
        this.Goods.Track(record.Id, name, connection);
        this.Enter(connection, record);
        return (connection, record);
    }

    public void Enter(ulong connection, CharacterRecord record)
    {
        this.Note("enter", connection, this.Directory.TryEnterWorld(connection, record).Status);
        _online[record.Name] = connection;
        _social?.Presence.OnPlayerEntered(connection, record.Id, record.Name, connection);
        this.Stage.Step(4);
        _services.Flush();
    }

    public void Leave(ulong connection, CharacterRecord record)
    {
        this.Note("leave", connection, this.Directory.LeaveWorld(connection));
        _online.Remove(record.Name);
        _social?.Presence.OnPlayerLeft(connection);
        _services.Flush();
    }

    public PlayerState State(ulong connection) => ScriptStage.State(this.Town, connection);

    /// <summary>Ticks until the request is answered, and writes out what the services sent.</summary>
    public async Task ServeAsync(Task request)
    {
        await this.Stage.ServeAsync(request).ConfigureAwait(false);
        if (_social is { } social)
        {
            await social.Flushing.FlushAsync().ConfigureAwait(false);
        }

        _services.Flush();
    }

    /// <summary>Ticks until the commit of <paramref name="request"/> has reached its store and waits there.</summary>
    public void TickUntilHeld(Task request, Task entered)
    {
        for (int i = 0; i < 100 && !entered.IsCompleted && !request.IsCompleted; i++)
        {
            SpinWait.SpinUntil(() => entered.IsCompleted || request.IsCompleted || this.HasWaitingWork(), TimeSpan.FromSeconds(30))
                .Should().BeTrue();
            if (!entered.IsCompleted && !request.IsCompleted)
            {
                this.Stage.Step(1);
            }
        }

        entered.IsCompleted.Should().BeTrue("the commit must reach the store");
    }

    public bool HasWaitingWork() => this.Directory.Worlds.Any(WorldProbe.HasWaitingWork);

    public async Task<long> ListAsync(ulong connection, int slot, long price)
    {
        ItemSlot item = this.State(connection).Inventory.GetSlot(slot);
        await this.ServeAsync(this.Auction.CreateAsync(connection, slot, (ushort)item.ItemId, item.Quantity, price).AsTask()).ConfigureAwait(false);
        Guid seller = this.State(connection).SourceCharacter.Id;
        IReadOnlyList<AuctionListingRecord> listed = await this.Stores.Auction.ListBySellerAsync(seller).ConfigureAwait(false);
        return listed.Single().ListingId;
    }

    public async Task<long> DeliverAsync(CharacterRecord to, long gold, params ItemSlot[] items)
    {
        long now = this.Clock.Now.ToUnixTimeMilliseconds();
        await this.Stores.Mail.DeliverAsync(
            new MailRecord((long)++_connections, Guid.Empty, "Herald", to.Id, to.Name, "Take this.", gold, items, now + 86_400_000L), now)
            .ConfigureAwait(false);
        MailInbox inbox = await this.Stores.Mail.ListAsync(to.Id, 0, 20, now).ConfigureAwait(false);
        return inbox.Mails.Single(m => m.HasContents).MailId;
    }

    public async Task FoundGuildAsync(ulong leader)
    {
        await this.ServeAsync(this.Social.Requests.GuildAsync(leader, GuildVerb.Create, null, "Iron Oath", "IO").AsTask()).ConfigureAwait(false);
        IReadOnlyList<GuildRecord> guilds = await this.Stores.Social.Guilds.LoadGuildsAsync().ConfigureAwait(false);
        this.Goods.Guild = guilds.Single().GuildId;
    }

    public Task VaultAsync(ulong connection, GuildVaultAction action, int vaultSlot, int bagSlot, int quantity, long gold, uint item) =>
        this.ServeAsync(this.VaultRequestAsync(connection, action, vaultSlot, bagSlot, quantity, gold, item));

    public Task VaultRequestAsync(ulong connection, GuildVaultAction action, int vaultSlot, int bagSlot, int quantity, long gold, uint item) =>
        this.Social.Requests.VaultAsync(connection, action, (byte)vaultSlot, (ushort)bagSlot, (ushort)quantity, (ushort)item, gold).AsTask();

    /// <summary>Writes what changed in anybody's holdings and checks that the step left the sum as <paramref name="expected"/>.</summary>
    public async Task<SortedDictionary<uint, long>> CountAsync(string step, SortedDictionary<uint, long>? expected = null)
    {
        (List<string> lines, SortedDictionary<uint, long> sum) = await this.Goods.ReadAsync(this.Directory).ConfigureAwait(false);
        // Only what changed since the last count: everything held, every time, would bury the transcript.
        foreach (string line in _held.Except(lines, StringComparer.Ordinal))
        {
            this.Note("gone", line);
        }

        foreach (string line in lines.Except(_held, StringComparer.Ordinal))
        {
            this.Note("holds", line);
        }

        _held = lines;

        if (expected is not null)
        {
            sum.Should().Equal(expected, "'{0}' may move goods but not make or lose them", step);
        }

        return sum;
    }

    private async Task StartAsync()
    {
        this.Directory = TestWorld.CreateDirectory(_text, d => d with
        {
            RiftStore = TestWorld.EphemeralDatabase.Rift,
            ChunkDeltaStore = this.Stores.ChunkDeltas,
            CharacterStore = this.Stores.Characters,
            FarmPlots = this.Stores.FarmPlots,
            WorldRows = this.Stores.WorldRows,
            TraderStock = this.Stores.TraderStocks,
            Economy = this.Economy,
            Entropy = TestGameplayEntropy.Create(171UL),
            Time = this.Clock,
        });
        await this.Directory.InitializeAllFromStoreAsync().ConfigureAwait(false);
        this.Directory.Shared.Notices.Set(_notices);
        this.Stage = new ScriptStage(this.Clock, this.Directory.StepFixedTick, this.HasWaitingWork, _services.Flush);
        this.Stores.AsyncWriteGate = async (table, _, ct) =>
        {
            if ((table is "auctions" or "mails" or "guild_vault_slots" or "guilds" or "guild_vault_log") && _commitRelease is { } commitRelease)
            {
                _commitRelease = null;
                _commitEntered!.TrySetResult();
                await commitRelease.Task.WaitAsync(ct).ConfigureAwait(false);
            }
        };
        this.Auction = new AuctionService(
            this.Stores.Auction, this.Directory.AuctionSteps, _services, () => this.Economy.Config.Auction, NullLogger.Instance, this.Clock);
        this.Mail = new MailService(
            this.Stores.Mail, this.Directory.MailSteps, new MailPost(_services, name => _online.GetValueOrDefault(name)),
            new MailChatRules(
                new ChatParts(new ChatRules(), new SocialDesk.Recorder(), this.Stores.ChatModeration, this.Clock).Moderation, []),
            () => this.Economy.Config.Mail, NullLogger.Instance, this.Clock);
        _social = new SocialParts(
            new SocialRules(), _services, _notices, new ChatProfanityMask([]), this.Stores.Social, () => 100L, time: this.Clock,
            vault: this.Stores.GuildVault, vaultWorld: this.Directory.VaultSteps, vaultConfig: () => this.Economy.Config.Guild,
            gold: this.Directory.SendersChat);
        _social.Load(await this.Stores.Social.Guilds.LoadGuildsAsync().ConfigureAwait(false));
    }
}

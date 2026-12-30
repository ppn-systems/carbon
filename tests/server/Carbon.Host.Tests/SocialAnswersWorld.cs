// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Carbon.Abstractions.Social;
using Carbon.Abstractions.World;
using Carbon.Abstractions.World.Commerce;
using Carbon.Application.Chat;
using Carbon.Application.Social;
using Carbon.Application.World.Core;
using Carbon.Contracts.Social.Guilds;
using Carbon.Social.Guilds;
using Carbon.Testing;

namespace Carbon.Host.Tests;

/// <summary>
/// One server's social side with a fixed cast. Knights (KN): Lea leads, Off and Odo are officers, Mem and the offline
/// Gone are members; App and the offline Abs applied. Rangers (RG): Solo alone; App applied there too. Str is in no
/// guild, Blk blocked everyone, and Pal is a friend of each sender. Only <see cref="Build"/> knows how the social
/// side is made.
/// </summary>
internal sealed class SocialAnswersWorld : IDisposable
{
    public const string Sender = "Str,Mem,Off,Lea,Solo";

    private static readonly DateTimeOffset s_start = new(2026, 12, 1, 12, 0, 0, TimeSpan.Zero);
    private static readonly string[] s_online = ["Lea", "Off", "Mem", "Solo", "Str", "App", "Blk", "Odo", "Pal"];

    private readonly Dictionary<string, Guid> _ids = [];
    private readonly Dictionary<string, ulong> _connections = [];
    private readonly ChatParts _chat;
    private IDisposable _social = null!;

    private SocialAnswersWorld(SocialRules rules)
    {
        _chat = new ChatParts(new ChatRules(), this.Log, null, this.Time);
        this.Rules = rules;
    }

    public ManualClock Time { get; } = new(s_start);

    public SocialAnswersLog Log { get; } = new();

    public SocialRules Rules { get; }

    public ISocialService Social { get; private set; } = null!;

    public IPlayerPresenceObserver Presence { get; private set; } = null!;

    public long Cost { get; set; }

    public static async Task<SocialAnswersWorld> CreateAsync(SocialRules? rules = null, Func<SocialAnswersWorld, Task>? seed = null, bool failFriendReads = false)
    {
        SocialAnswersWorld world = new(rules ?? new SocialRules());
        await world.SeedCastAsync().ConfigureAwait(false);
        if (seed is not null)
        {
            await seed(world).ConfigureAwait(false);
        }

        await world.Build().ConfigureAwait(false);
        world.Log.FailFriendReads = failFriendReads;
        foreach (string name in s_online)
        {
            world.Enter(name);
        }

        foreach (string name in s_online.Where(n => n != "Blk"))
        {
            await world._chat.BlockLists.SetBlockedAsync(world.Connection("Blk"), name, block: true).ConfigureAwait(false);
        }

        world.Log.Clear();
        return world;
    }

    public Guid Id(string name)
    {
        if (!_ids.TryGetValue(name, out Guid id))
        {
            id = new Guid(_ids.Count + 1, 0, 0, new byte[8]);
            _ids[name] = id;
            this.Log.NameCharacter(id, name);
        }

        return id;
    }

    public ulong Connection(string name)
    {
        if (!_connections.TryGetValue(name, out ulong connection))
        {
            connection = (ulong)_connections.Count + 1UL;
            _connections[name] = connection;
            this.Log.Name(connection, name);
        }

        return connection;
    }

    public void Enter(string name)
    {
        ulong connection = this.Connection(name);
        ulong power = 101UL + connection;
        _chat.Presence.OnPlayerEntered(connection, this.Id(name), name, power);
        this.Presence.OnPlayerEntered(connection, this.Id(name), name, connection, power, 3);
    }

    public void Leave(string name)
    {
        _chat.Presence.OnPlayerLeft(this.Connection(name));
        this.Presence.OnPlayerLeft(this.Connection(name));
    }

    /// <summary>Answers the last offer raised.</summary>
    public void Answer(bool accept)
    {
        (ulong connection, uint offer) = this.Log.Offers[^1];
        this.Log.Add(accept ? "> accept" : "> decline");
        _chat.Answers.Answer(connection, offer, accept);
    }

    public ValueTask FriendAsync(string who, FriendVerb action, string? target) => this.Social.FriendAsync(this.Connection(who), action, target ?? string.Empty);

    public ValueTask GuildAsync(string who, GuildVerb action, string? target = null, string? name = null, string? tag = null, string? notice = null) =>
        this.Social.GuildAsync(this.Connection(who), action, target, name, tag, notice);

    public void Dispose() => _social.Dispose();

    private async Task Build()
    {
        SocialParts social = new(
            this.Rules, this.Log, _chat.Notices, new ChatProfanityMask(["fuck"]), this.Log.Stores, () => this.Cost, _chat.BlockLists, new EmptyWallet(), this.Time);
        social.Load(
            await this.Log.Stores.Guilds.LoadGuildsAsync().ConfigureAwait(false),
            await this.Log.Stores.Applications.LoadGuildApplicationsAsync().ConfigureAwait(false));
        this.Social = social.Requests;
        this.Presence = social.Presence;
        _social = social;
    }

    private async Task SeedCastAsync()
    {
        foreach (string name in s_online)
        {
            _ = this.Connection(name);
        }

        long then = s_start.ToUnixTimeSeconds() - 1000L;
        GuildMember Seat(string name, GuildRank rank, long lastOnline = 0L) => new(this.Id(name), name, rank, 100UL, 1, lastOnline, then);

        await this.Log.SeedAsync(new GuildRecord(
            this.Id("Knights"), "Knights", "KN", s_start.AddDays(-2),
            [Seat("Lea", GuildRank.Leader), Seat("Off", GuildRank.Officer), Seat("Mem", GuildRank.Member), Seat("Gone", GuildRank.Member, then), Seat("Odo", GuildRank.Officer)],
            "Old notice", 4)).ConfigureAwait(false);
        await this.Log.SeedAsync(new GuildRecord(this.Id("Rangers"), "Rangers", "RG", s_start.AddDays(-1), [Seat("Solo", GuildRank.Leader)])).ConfigureAwait(false);
        await this.Log.SeedAsync(new GuildApplicationRecord(this.Id("Knights"), this.Id("App"), "App", s_start.AddHours(-2), 150UL, 2)).ConfigureAwait(false);
        await this.Log.SeedAsync(new GuildApplicationRecord(this.Id("Knights"), this.Id("Abs"), "Abs", s_start.AddHours(-1), 160UL, 2)).ConfigureAwait(false);
        await this.Log.SeedAsync(new GuildApplicationRecord(this.Id("Rangers"), this.Id("App"), "App", s_start.AddHours(-2), 150UL, 2)).ConfigureAwait(false);
        foreach (string name in Sender.Split(','))
        {
            await this.Log.SeedAsync(new FriendRecord(this.Id(name), name, 120UL, 1, then), new FriendRecord(this.Id("Pal"), "Pal", 130UL, 2, then))
                .ConfigureAwait(false);
        }
    }

    /// <summary>Every founding with a price fails.</summary>
    private sealed class EmptyWallet : IGoldFeeCollector
    {
        public ValueTask<bool> TryChargeGoldAsync(ulong connectionId, long gold) => ValueTask.FromResult(false);
    }
}

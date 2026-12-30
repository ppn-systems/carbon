// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Threading.Tasks;
using Carbon.Abstractions.Chat;
using Carbon.Abstractions.Persistence.Identity;
using Carbon.Abstractions.Social.Parties;
using Carbon.Application.Parties;
using Carbon.Application.World;
using Carbon.Application.World.Actors;
using Carbon.Application.World.Players;
using Carbon.Contracts.Entities.Presence;
using Carbon.Contracts.Social.Notices;
using Carbon.Contracts.Social.Parties;
using Carbon.Economy.Currency;
using Carbon.Progression.Actors;
using Carbon.Simulation.ECS;

namespace Carbon.Host.Tests;

/// <summary>The shipped worlds with parties attached, a clock the test moves and monsters killed on demand.</summary>
internal sealed class PartyFixture : IDisposable
{
    private readonly Dictionary<ulong, string> _names = [];
    private ulong _nextMonster = 900_000UL;

    private PartyFixture(GuildWarFixture game)
    {
        this.Game = game;
        this.Parties = new PartyParts(
            new PartyRules(), this.Sink, this.Notices, connection => game.Directory.ResolveForConnection(connection).WorldId, this.Blocks, game.Time);
        game.Directory.Shared.JoinParties(this.Parties.Roster, this.Parties.Heartbeat);
        game.Directory.Shared.Presence.Set(this.Parties.Presence);
    }

    public GuildWarFixture Game { get; }

    public PartyParts Parties { get; }

    public FakeNotices Notices { get; } = new();

    public FakeBlocks Blocks { get; } = new();

    public FakeSink Sink { get; } = new();

    public static async Task<PartyFixture> CreateAsync() => new(await GuildWarFixture.CreateAsync().ConfigureAwait(true));

    public async Task<ulong> EnterAsync(string name)
    {
        ulong connection = await this.Game.EnterAsync(name).ConfigureAwait(true);
        _names[connection] = name;
        return connection;
    }

    public async Task<ulong[]> PartyAsync(params string[] names)
    {
        ulong[] connections = new ulong[names.Length];
        for (int i = 0; i < names.Length; i++)
        {
            connections[i] = await this.EnterAsync(names[i]).ConfigureAwait(true);
            if (i > 0)
            {
                this.Invite(connections[0], connections[i]);
                this.Notices.Answer(connections[i], accept: true);
            }
        }

        return connections;
    }

    public void Invite(ulong from, ulong to) => this.Parties.Service.Command(from, PartyVerb.Invite, _names[to]);

    public string[] Members(ulong connection) => this.Sink.Statuses.TryGetValue(connection, out PartyStatusView? view) ? [.. view.Members.Select(static m => m.Name)] : [];

    public string Leader(ulong connection)
    {
        PartyStatusView view = this.Sink.Statuses[connection];
        return view.Members[view.LeaderIndex].Name;
    }

    /// <summary>Kills a fresh monster by the attacker's hand through the same two steps a finishing hit runs.</summary>
    public void Kill(ulong attacker, ulong reward, ushort level = 1, Vector2? at = null)
    {
        AuthoritativeWorld world = this.Game.WorldOf(attacker);
        PlayerState player = this.Game.Player(attacker);
        Vector2 position = at ?? this.Game.Position(attacker);
        ulong netId = ++_nextMonster;
        Entity monster = world.Simulation.SpawnNetworkEntity(netId, position, 8f);
        WorldProbe.Actors(world)[netId] =
            new NpcActorProfile(EntityKind.Monster, WorldActorCatalog.WildSlime, "slime", level, position, 100f, 1f, 8f, 1f, reward, "slime");
        world.HitPay.Pay(player, netId, 40f, false);
        world.HitPay.Pay(player, netId, 60f, true);
        world.Hurters.Note(player, netId);
        world.Deaths.Die(monster);
    }

    /// <summary>Owner and currency of every stack on the ground.</summary>
    public List<(Guid Owner, CurrencyKind Currency)> GroundLoot(ulong connection) =>
        WorldProbe.GroundStacks(this.Game.WorldOf(connection));

    /// <summary>Drops a monster's gold pile beside the picker and picks it up.</summary>
    public void PickUpGold(ulong picker, long amount) =>
        WorldProbe.DropAndPickUpGold(this.Game.WorldOf(picker), this.Game.Player(picker), this.Game.Position(picker), amount);

    /// <summary>Disconnects and returns the saved record to enter again with.</summary>
    public async Task<CharacterRecord> DisconnectAsync(ulong connection)
    {
        CharacterRecord record = await this.Game.SavedAsync(connection).ConfigureAwait(true);
        _ = this.Game.Directory.LeaveWorld(connection);
        return record;
    }

    public void Dispose() => this.Game.Dispose();

    internal sealed class FakeNotices : ISystemNoticeService
    {
        private readonly Dictionary<ulong, Action<bool>> _offers = [];

        public List<(ulong Connection, SystemNoticeKind Kind, string[] Args)> Lines { get; } = [];

        public int Offers { get; private set; }

        /// <summary>Gets or sets who else hears of each line as it goes out, for a transcript.</summary>
        public Action<ulong, SystemNoticeKind, string[]>? Notified { get; set; }

        public void Notify(ulong connectionId, SystemNoticeKind kind, params string[] args)
        {
            this.Lines.Add((connectionId, kind, args));
            this.Notified?.Invoke(connectionId, kind, args);
        }

        public void Announce(string text)
        {
        }

        public uint Offer(ulong connectionId, SystemNoticeKind kind, TimeSpan lifetime, Action<bool> onAnswer, params string[] args)
        {
            _offers[connectionId] = onAnswer;
            this.Lines.Add((connectionId, kind, args));
            return (uint)++this.Offers;
        }

        public void Answer(ulong connectionId, bool accept)
        {
            if (_offers.Remove(connectionId, out Action<bool>? answer))
            {
                answer(accept);
            }
        }
    }

    internal sealed class FakeBlocks : IChatBlockList
    {
        public HashSet<(ulong Connection, string Name)> Blocked { get; } = [];

        public bool IsBlocking(ulong connectionId, string name) => this.Blocked.Contains((connectionId, name));
    }

    internal sealed class FakeSink : IPartyOutboundSink
    {
        public Dictionary<ulong, PartyStatusView> Statuses { get; } = [];

        public List<(ulong[] Recipients, byte Slot, PartyVitalsSnapshot Vitals)> Vitals { get; } = [];

        public List<(ulong[] Recipients, string Sender, int TileX, int TileY, PartyPingKind Kind)> Pings { get; } = [];

        public void SendPartyPingedEvent(ReadOnlySpan<ulong> recipientConnectionIds, string senderName, int tileX, int tileY, PartyPingKind kind) =>
            this.Pings.Add((recipientConnectionIds.ToArray(), senderName, tileX, tileY, kind));

        public void SendPartyChangedEvent(ulong connectionId, PartyStatusView view) => this.Statuses[connectionId] = view;

        public void SendPartyVitalsChangedEvent(ReadOnlySpan<ulong> recipientConnectionIds, byte slot, in PartyVitalsSnapshot vitals) =>
            this.Vitals.Add((recipientConnectionIds.ToArray(), slot, vitals));
    }
}

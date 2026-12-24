// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Reflection;
using System.Threading.Tasks;
using Carbon.Abstractions.Chat;
using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.Social;
using Carbon.Application.Parties;
using Carbon.Application.World;
using Carbon.Application.World.Actors;
using Carbon.Application.World.Players;
using Carbon.Contracts.Entities;
using Carbon.Contracts.Social;
using Carbon.Economy.Currency;
using Carbon.Progression.Actors;

namespace Carbon.Host.Tests;

/// <summary>The shipped worlds with parties attached, a clock the test moves and monsters killed on demand.</summary>
internal sealed class PartyFixture : IDisposable
{
    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;

    private readonly Dictionary<ulong, string> _names = [];
    private ulong _nextMonster = 900_000UL;

    private PartyFixture(GuildWarFixture game)
    {
        this.Game = game;
        this.Parties = new PartyService(new PartyRules(), this.Sink, this.Notices, this.Blocks, game.Time);
        game.Directory.AttachParties(this.Parties);
        game.Directory.Presence = this.Parties;
    }

    public GuildWarFixture Game { get; }

    public PartyService Parties { get; }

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

    public void Invite(ulong from, ulong to) => this.Parties.Command(from, PartyAction.Invite, _names[to]);

    public string[] Members(ulong connection) => this.Sink.Statuses.TryGetValue(connection, out PartyStatusView? view) ? view.Names : [];

    public string Leader(ulong connection)
    {
        PartyStatusView view = this.Sink.Statuses[connection];
        return view.Names[view.LeaderIndex];
    }

    /// <summary>Kills a fresh monster by the attacker's hand through the same two steps a finishing hit runs.</summary>
    public void Kill(ulong attacker, ulong reward, ushort level = 1, Vector2? at = null)
    {
        AuthoritativeWorld world = this.Game.WorldOf(attacker);
        PlayerState player = this.Game.Player(attacker);
        Vector2 position = at ?? this.Game.Position(attacker);
        ulong netId = ++_nextMonster;
        _ = world.Simulation.SpawnNetworkEntity(netId, position, 8f);
        Field<Dictionary<ulong, NpcActorProfile>>(world, "_actorsByNetworkId")[netId] =
            new NpcActorProfile(EntityKind.Monster, WorldActorCatalog.WildSlime, "slime", level, position, 100f, 1f, 8f, 1f, 1U, reward);
        world.Rewards.OnDamaged(player, netId, 40f, false);
        world.Rewards.OnDamaged(player, netId, 60f, true);
        world.Rewards.OnKilled(player, netId, position);
    }

    /// <summary>Owner and currency of every stack on the ground.</summary>
    public List<(Guid Owner, CurrencyKind Currency)> GroundLoot(ulong connection)
    {
        AuthoritativeWorld world = this.Game.WorldOf(connection);
        object service = Field<object>(world, "_groundLoot");
        List<(Guid, CurrencyKind)> stacks = [];
        foreach (object entry in Field<IDictionary>(service, "_byNetworkId").Values)
        {
            Type type = entry.GetType();
            stacks.Add(((Guid)type.GetProperty("OwnerCharacterId")!.GetValue(entry)!, (CurrencyKind)type.GetProperty("Currency")!.GetValue(entry)!));
        }

        return stacks;
    }

    /// <summary>Drops a monster's gold pile beside the picker and picks it up.</summary>
    public void PickUpGold(ulong picker, long amount)
    {
        AuthoritativeWorld world = this.Game.WorldOf(picker);
        object service = Field<object>(world, "_groundLoot");
        IDictionary stacks = Field<IDictionary>(service, "_byNetworkId");
        HashSet<ulong> before = [.. stacks.Keys.Cast<ulong>()];
        Vector2 at = this.Game.Position(picker);
        MethodInfo spawn = service.GetType().GetMethod("SpawnCurrency")!;
        object claim = Activator.CreateInstance(spawn.GetParameters()[3].ParameterType.GetElementType()!, Guid.Empty, 0UL, 0UL, 3_000UL)!;
        _ = spawn.Invoke(service, [at, CurrencyKind.Gold, amount, claim, CurrencyReason.MonsterLoot]);
        ulong pile = stacks.Keys.Cast<ulong>().Single(id => !before.Contains(id));
        object pickup = Field<object>(world, "_lootPickup");
        _ = pickup.GetType().GetMethod("TryPickup")!.Invoke(pickup, [this.Game.Player(picker), pile, 10_000f]);
    }

    /// <summary>Disconnects and returns the saved record to enter again with.</summary>
    public async Task<CharacterRecord> DisconnectAsync(ulong connection)
    {
        CharacterRecord record = await this.Game.SavedAsync(connection).ConfigureAwait(true);
        _ = this.Game.Directory.LeaveWorld(connection);
        return record;
    }

    public void Dispose() => this.Game.Dispose();

    private static T Field<T>(object owner, string name) => (T)owner.GetType().GetField(name, Private)!.GetValue(owner)!;

    internal sealed class FakeNotices : ISystemNoticeService
    {
        private readonly Dictionary<ulong, Action<bool>> _offers = [];

        public List<(ulong Connection, SystemNoticeKind Kind, string[] Args)> Lines { get; } = [];

        public int Offers { get; private set; }

        public void Notify(ulong connectionId, SystemNoticeKind kind, params string[] args) => this.Lines.Add((connectionId, kind, args));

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

        public void SendPartyPing(ReadOnlySpan<ulong> recipientConnectionIds, string senderName, int tileX, int tileY, PartyPingKind kind) =>
            this.Pings.Add((recipientConnectionIds.ToArray(), senderName, tileX, tileY, kind));

        public void SendPartyStatus(ulong connectionId, PartyStatusView view) => this.Statuses[connectionId] = view;

        public void SendPartyVitals(ReadOnlySpan<ulong> recipientConnectionIds, byte slot, in PartyVitalsSnapshot vitals) =>
            this.Vitals.Add((recipientConnectionIds.ToArray(), slot, vitals));
    }
}

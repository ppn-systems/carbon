// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.World.Snapshots;
using Carbon.Contracts.Adventures.Rifts;
using Carbon.Contracts.Social.Parties;
using FluentAssertions;
using Xunit;
using Hero = Carbon.Host.Tests.RiftWorldFixture.Hero;

namespace Carbon.Host.Tests;

/// <summary>
/// Every step of the life of rift offers for parties of two, three and five, written down: the reply, the states and
/// chat lines in the order they went out, where everyone stands and the pair held for them. The text is compared with
/// <c>Recordings/rift-offers.txt</c>; a change of the code's shape leaves it as it is.
/// </summary>
[Collection(PacketRegistryTestGroup.Name)]
public sealed class RiftOfferRecordingTests
{
    private static readonly string[] s_names = ["An", "Binh", "Chi", "Dung", "Em"];

    private static readonly int[] s_sizes = [2, 3, 5];

    [Fact]
    public async Task EveryWayAnOfferGoes_StaysAsItWasRecorded()
    {
        string now = await RecordAsync().ConfigureAwait(true);
        string again = await RecordAsync().ConfigureAwait(true);
        again.Should().Be(now, "the same run is written the same way twice");

        string path = Path.Combine(AppContext.BaseDirectory, "Recordings", "rift-offers.txt");
        string expected = File.Exists(path) ? (await File.ReadAllTextAsync(path).ConfigureAwait(true)).ReplaceLineEndings("\n") : string.Empty;
        if (now != expected)
        {
            string written = Path.Combine(Path.GetTempPath(), "carbon-recording-rift-offers.txt");
            await File.WriteAllTextAsync(written, now).ConfigureAwait(true);
            Assert.Fail($"the behaviour recorded in Recordings/rift-offers.txt stays; what happens now is in {written}");
        }
    }

    private static async Task<string> RecordAsync()
    {
        StringBuilder text = new();
        await RefusalsAsync(new Script(text, "refusals", 2)).ConfigureAwait(true);
        foreach (int size in s_sizes)
        {
            await AnswersAsync(text, size).ConfigureAwait(true);
            await ChangesAsync(text, size).ConfigureAwait(true);
            await TimeUpAsync(text, size).ConfigureAwait(true);
            await LeaderAsync(text, size).ConfigureAwait(true);
        }

        await ZonesAsync(text).ConfigureAwait(true);
        await OtherPartyAsync(new Script(text, "the old party's offer and the new one's", 3, extra: 1)).ConfigureAwait(true);
        await ClosedDoorsAsync(new Script(text, "closed doors over a waiting offer", 3)).ConfigureAwait(true);
        return text.ToString();
    }

    private static async Task RefusalsAsync(Script s)
    {
        Hero solo = s.Fixture.Join("Solo");
        s.Know(solo);
        Hero an = s.Party[0];
        Hero binh = s.Party[1];
        await s.SendAsync(solo, WorldAsks.Rift.Query).ConfigureAwait(true);
        await s.SendAsync(solo, WorldAsks.Rift.Open, 1).ConfigureAwait(true);
        await s.SendAsync(solo, WorldAsks.Rift.Agree).ConfigureAwait(true);
        await s.SendAsync(solo, WorldAsks.Rift.Decline).ConfigureAwait(true);
        await s.SendAsync(solo, WorldAsks.Rift.Leave).ConfigureAwait(true);
        await s.SendAsync(binh, WorldAsks.Rift.Open, 1).ConfigureAwait(true);
        await s.SendAsync(an, (WorldAsks.Rift)9).ConfigureAwait(true);
        await s.SendAsync(an, WorldAsks.Rift.Open, 0).ConfigureAwait(true);
        await s.SendAsync(an, WorldAsks.Rift.Open, 21).ConfigureAwait(true);
        await s.SendAsync(an, WorldAsks.Rift.Open, 2).ConfigureAwait(true);
        s.Note("wrong npc", await s.Fixture.Directory.SubmitRiftCommandAsync(an.Connection, WorldAsks.Rift.Open, 1UL, 1).ConfigureAwait(true));
        s.Fixture.Move(an, new Vector2(0f, 2000f));
        await s.SendAsync(an, WorldAsks.Rift.Open, 1).ConfigureAwait(true);
        s.Fixture.StandByKeeper(an);
        await s.TravelAsync(binh, "overworld").ConfigureAwait(true);
        await s.SendAsync(binh, WorldAsks.Rift.Query).ConfigureAwait(true);
        // Nobody else in Skyhaven: the leader is offered a rift for one, and puts it off (ADR-189).
        await s.SendAsync(an, WorldAsks.Rift.Open, 1).ConfigureAwait(true);
        await s.SendAsync(an, WorldAsks.Rift.Decline).ConfigureAwait(true);
        await s.TravelAsync(binh, "skyhaven").ConfigureAwait(true);
        s.Fixture.StandByKeeper(binh);
        s.Fixture.Directory.Doors.IsClosed = true;
        await s.SendAsync(an, WorldAsks.Rift.Open, 1).ConfigureAwait(true);
        await s.SendAsync(an, WorldAsks.Rift.Query).ConfigureAwait(true);
        s.Fixture.Directory.Doors.IsClosed = false;
        s.Store.Fails = true;
        await s.SendAsync(an, WorldAsks.Rift.Query).ConfigureAwait(true);
        await s.SendAsync(an, WorldAsks.Rift.Open, 1).ConfigureAwait(true);
        s.Store.Fails = false;
        s.Store.FailsFor = binh.Record.Id;
        await s.SendAsync(an, WorldAsks.Rift.Open, 1).ConfigureAwait(true);
        s.Store.FailsFor = null;
        await s.SendAsync(an, WorldAsks.Rift.Open, 1).ConfigureAwait(true);
        await s.SendAsync(an, WorldAsks.Rift.Open, 1).ConfigureAwait(true);
        s.Fixture.Directory.Doors.IsClosed = true;
        await s.SendAsync(binh, WorldAsks.Rift.Agree).ConfigureAwait(true);
        await s.SendAsync(binh, WorldAsks.Rift.Decline).ConfigureAwait(true);
        s.Fixture.Directory.Doors.IsClosed = false;
        await s.SendAsync(an, WorldAsks.Rift.Open, 1).ConfigureAwait(true);
        await s.SendAsync(binh, WorldAsks.Rift.Agree).ConfigureAwait(true);
        s.Ticks(2);
        await s.SendAsync(an, WorldAsks.Rift.Leave).ConfigureAwait(true);
        s.Ticks(2);
        await s.SendAsync(binh, WorldAsks.Rift.Leave).ConfigureAwait(true);
        s.Ticks(3);
    }

    // Agree, decline and agree again, the leader's decline, and the last answer of each kind.
    private static async Task AnswersAsync(StringBuilder text, int size)
    {
        Script s = new(text, $"{size}: everyone agrees", size);
        await s.OpenAsync().ConfigureAwait(true);
        for (int i = 1; i < size; i++)
        {
            await s.SendAsync(s.Party[i], WorldAsks.Rift.Query).ConfigureAwait(true);
            await s.SendAsync(s.Party[i], WorldAsks.Rift.Agree).ConfigureAwait(true);
            s.Ticks(1);
        }

        s.Ticks(2);

        s = new Script(text, $"{size}: agree, decline, agree again", size);
        await s.OpenAsync().ConfigureAwait(true);
        if (size > 2)
        {
            await s.SendAsync(s.Party[1], WorldAsks.Rift.Agree).ConfigureAwait(true);
            await s.SendAsync(s.Party[1], WorldAsks.Rift.Decline).ConfigureAwait(true);
            await s.SendAsync(s.Party[1], WorldAsks.Rift.Agree).ConfigureAwait(true);
            s.Ticks(1);
        }

        for (int i = size > 2 ? 2 : 1; i < size; i++)
        {
            await s.SendAsync(s.Party[i], WorldAsks.Rift.Decline).ConfigureAwait(true);
            s.Ticks(1);
        }

        s.Ticks(2);
        await s.SendAsync(s.Party[1], WorldAsks.Rift.Query).ConfigureAwait(true);

        s = new Script(text, $"{size}: everyone declines", size);
        await s.OpenAsync().ConfigureAwait(true);
        for (int i = 1; i < size; i++)
        {
            await s.SendAsync(s.Party[i], WorldAsks.Rift.Decline).ConfigureAwait(true);
        }

        s.Ticks(2);

        s = new Script(text, $"{size}: the leader declines", size);
        await s.OpenAsync().ConfigureAwait(true);
        await s.SendAsync(s.Party[1], WorldAsks.Rift.Agree).ConfigureAwait(true);
        await s.SendAsync(s.Party[0], WorldAsks.Rift.Decline).ConfigureAwait(true);
        s.Ticks(2);
    }

    // Each thing that happens to a member between the offer and the start, before and after they agreed.
    private static async Task ChangesAsync(StringBuilder text, int size)
    {
        foreach (string change in (string[])["dies", "trades", "disconnects", "comes back", "leaves Skyhaven", "leaves the party"])
        {
            foreach (bool agreedFirst in size > 2 ? (bool[])[true, false] : [false])
            {
                Script s = new(text, $"{size}: the second member {change}, {(agreedFirst ? "after" : "before")} agreeing", size);
                await s.OpenAsync().ConfigureAwait(true);
                Hero member = s.Party[1];
                // In a party of two the member's agreement would set out at once.
                if (agreedFirst && size > 2)
                {
                    await s.SendAsync(member, WorldAsks.Rift.Agree).ConfigureAwait(true);
                }

                member = await s.ApplyAsync(member, change).ConfigureAwait(true);
                s.Ticks(2);
                if (change is "comes back" or "dies" or "trades")
                {
                    await s.SendAsync(member, WorldAsks.Rift.Agree).ConfigureAwait(true);
                    s.Ticks(1);
                }

                for (int i = 2; i < size; i++)
                {
                    await s.SendAsync(s.Party[i], WorldAsks.Rift.Agree).ConfigureAwait(true);
                }

                s.Ticks(2);
                s.TimeUp();
            }
        }
    }

    private static async Task TimeUpAsync(StringBuilder text, int size)
    {
        for (int agreed = 1; agreed <= Math.Min(size, 3); agreed++)
        {
            Script s = new(text, $"{size}: time up with {agreed} agreed", size);
            await s.OpenAsync().ConfigureAwait(true);

            // The last of them to agree would set a full party out at once.
            for (int i = 1; i < agreed && i < size - 1; i++)
            {
                await s.SendAsync(s.Party[i], WorldAsks.Rift.Agree).ConfigureAwait(true);
            }

            s.TimeUp();
        }

        if (size == 5)
        {
            Script s = new(text, "5: a fifth member when four agreed", size);
            await s.OpenAsync().ConfigureAwait(true);
            for (int i = 1; i < 4; i++)
            {
                await s.SendAsync(s.Party[i], WorldAsks.Rift.Agree).ConfigureAwait(true);
            }

            await s.SendAsync(s.Party[4], WorldAsks.Rift.Agree).ConfigureAwait(true);
            s.Ticks(3);
        }
    }

    private static async Task LeaderAsync(StringBuilder text, int size)
    {
        foreach (string change in (string[])["disconnects", "leaves Skyhaven", "leaves the party", "disbands"])
        {
            Script s = new(text, $"{size}: the leader {change}", size);
            await s.OpenAsync().ConfigureAwait(true);
            if (size > 2)
            {
                await s.SendAsync(s.Party[1], WorldAsks.Rift.Agree).ConfigureAwait(true);
            }

            _ = await s.ApplyAsync(s.Party[0], change).ConfigureAwait(true);
            s.Ticks(2);
            await s.SendAsync(s.Party[1], WorldAsks.Rift.Query).ConfigureAwait(true);
            s.TimeUp();
        }
    }

    private static async Task ZonesAsync(StringBuilder text)
    {
        Script s = new(text, "every zone taken, at the last agree and at time up", 2);
        s.Fixture.FillZones();
        await s.OpenAsync().ConfigureAwait(true);
        await s.SendAsync(s.Party[1], WorldAsks.Rift.Agree).ConfigureAwait(true);
        s.Ticks(2);

        s = new Script(text, "every zone taken at time up", 3);
        await s.OpenAsync().ConfigureAwait(true);
        await s.SendAsync(s.Party[1], WorldAsks.Rift.Agree).ConfigureAwait(true);
        s.Fixture.FillZones();
        s.TimeUp();
    }

    private static async Task OtherPartyAsync(Script s)
    {
        await s.OpenAsync().ConfigureAwait(true);
        Hero moved = s.Party[1];
        Hero leader = s.Extra[0];
        s.Command(moved, PartyAction.Leave);
        s.Command(leader, PartyAction.Invite, "Binh");
        s.Fixture.Notices.Answer(moved.Connection, accept: true);
        s.Ticks(1);
        await s.SendAsync(leader, WorldAsks.Rift.Open, 1).ConfigureAwait(true);
        await s.SendAsync(moved, WorldAsks.Rift.Query).ConfigureAwait(true);
        await s.SendAsync(moved, WorldAsks.Rift.Agree).ConfigureAwait(true);
        s.Ticks(3);
    }

    private static async Task ClosedDoorsAsync(Script s)
    {
        await s.OpenAsync().ConfigureAwait(true);
        await s.SendAsync(s.Party[1], WorldAsks.Rift.Agree).ConfigureAwait(true);
        s.Fixture.Directory.Doors.IsClosed = true;
        s.Note("doors closed");
        s.Ticks(2);
        s.TimeUp();
    }

    /// <summary>One fresh server with one party, and the text of what happens to it.</summary>
    private sealed class Script
    {
        private readonly StringBuilder _text;
        private readonly Dictionary<ulong, string> _names = [];
        private readonly List<Hero> _everyone = [];
        private int _tick;

        public Script(StringBuilder text, string title, int size, int extra = 0)
        {
            _text = text;
            _ = text.Append("== ").Append(title).Append('\n');
            this.Fixture = new RiftWorldFixture(this.Store);
            this.Party = this.Fixture.Party(s_names[..size]);
            this.Extra = [.. Enumerable.Range(0, extra).Select(i => this.Fixture.Join($"Other{i}"))];
            foreach (Hero hero in this.Party.Concat(this.Extra))
            {
                this.Know(hero);
            }

            this.Fixture.Sink.RiftStatusSent = (connection, status) => this.Line($"  -> {this.Name(connection)} {Text(status)}");
            this.Fixture.Notices.Notified = (connection, kind, args) => this.Line($"  .. {this.Name(connection)} {kind} {string.Join(',', args)}");
        }

        public RiftWorldFixture Fixture { get; }

        public FailingStore Store { get; } = new();

        public Hero[] Party { get; }

        public Hero[] Extra { get; }

        public void Know(Hero hero)
        {
            _names[hero.Connection] = hero.Record.Name;
            _ = _everyone.RemoveAll(h => h.Record.Id == hero.Record.Id);
            _everyone.Add(hero);
        }

        public void Note(string what) => this.Line(what);

        public void Note(string what, in RiftStatusSnapshot reply)
        {
            this.Line($"  <- {what}: {Text(reply)}");
            this.State();
        }

        public async Task OpenAsync() => await this.SendAsync(this.Party[0], WorldAsks.Rift.Open, 1).ConfigureAwait(false);

        public async Task SendAsync(Hero hero, WorldAsks.Rift action, int tier = 0)
        {
            this.Line($"{hero.Record.Name}: {action} {tier}");
            this.Note("reply", await this.Fixture.SendAsync(hero, action, tier).ConfigureAwait(false));
        }

        public void Command(Hero hero, PartyAction action, string? name = null)
        {
            this.Line($"{hero.Record.Name}: party {action} {name}");
            this.Fixture.Parties.Service.Command(hero.Connection, action, name);
        }

        public async Task TravelAsync(Hero hero, string worldId)
        {
            this.Line($"{hero.Record.Name}: to {worldId}");
            _ = await this.Fixture.Directory.Operator.SubmitAdminWorldTransferAsync(hero.Connection, worldId).ConfigureAwait(false);
        }

        public async Task<Hero> ApplyAsync(Hero hero, string change)
        {
            this.Line($"{hero.Record.Name} {change}");
            switch (change)
            {
                case "dies":
                    this.Fixture.Kill(hero);
                    break;
                case "trades":
                    await this.TradeAsync(hero, this.Party[0]).ConfigureAwait(false);
                    break;
                case "disconnects":
                    _ = await this.Fixture.DisconnectAsync(hero).ConfigureAwait(false);
                    break;
                case "comes back":
                    CharacterRecord saved = await this.Fixture.DisconnectAsync(hero).ConfigureAwait(false);
                    this.Ticks(1);
                    Hero back = this.Fixture.Join(hero.Record.Name, saved);
                    this.Know(back);
                    return back;
                case "leaves Skyhaven":
                    await this.TravelAsync(hero, "overworld").ConfigureAwait(false);
                    break;
                case "leaves the party":
                    this.Command(hero, PartyAction.Leave);
                    break;
                default:
                    this.Command(hero, PartyAction.Disband);
                    break;
            }

            return hero;
        }

        public void Ticks(int count)
        {
            for (int i = 0; i < count; i++)
            {
                _tick++;
                int before = _text.Length;
                _ = _text.Append("tick ").Append(_tick).Append('\n');
                int header = _text.Length;
                this.Fixture.Step(1);
                if (_text.Length == header)
                {
                    _text.Length = before;
                }
            }
        }

        /// <summary>Lets the offer's time run out and notes what is then true.</summary>
        public void TimeUp()
        {
            this.Ticks((RiftWorldFixture.OfferSeconds * RiftWorldFixture.TickRate) + 2);
            this.State();
        }

        private async Task TradeAsync(Hero hero, Hero partner)
        {
            ulong heroId = this.Fixture.State(hero).Session.PlayerNetworkId;
            ulong partnerId = this.Fixture.State(partner).Session.PlayerNetworkId;
            this.Fixture.Move(partner, this.Fixture.Position(hero));
            Task<Carbon.Abstractions.World.WorldMutationOutcome> asked = this.Fixture.Town.PlayerTrade.SubmitTradeRequestAsync(hero.Connection, partnerId).AsTask();
            this.Fixture.Step(1);
            _ = await asked.ConfigureAwait(false);
            Task<Carbon.Abstractions.World.WorldMutationOutcome> answered = this.Fixture.Town.PlayerTrade.SubmitTradeRespondAsync(partner.Connection, heroId, accept: true).AsTask();
            this.Fixture.Step(1);
            _ = await answered.ConfigureAwait(false);
        }

        // A state without what it does not say.
        private static string Text(in RiftStatusSnapshot status) => string.Join(
            ", ",
            status.ToString()[(nameof(RiftStatusSnapshot).Length + 3)..^2]
                .Split(", ")
                .Where(field => !field.EndsWith("= 0", StringComparison.Ordinal) && !field.EndsWith("= None", StringComparison.Ordinal) &&
                    !field.EndsWith("= False", StringComparison.Ordinal) && !field.EndsWith("= ", StringComparison.Ordinal))
                .Select(field => field.Replace(" = ", "=", StringComparison.Ordinal)));

        private string Name(ulong connection) => _names.TryGetValue(connection, out string? name) ? name : $"#{connection}";

        private void Line(string line) => _ = _text.Append(line).Append('\n');

        // Where everyone stands and what pair is held for them.
        private void State()
        {
            _ = _text.Append("     at");
            foreach (Hero hero in _everyone)
            {
                _ = _text.Append(' ').Append(hero.Record.Name).Append('=').Append(this.Fixture.WorldOf(hero).WorldId);
                if (this.Fixture.Rift.RiftLedger.TryGetHeld(hero.Record.Id, [hero.Record.Id], this.Fixture.Time.Now, out RiftModifier first, out RiftModifier second, out _))
                {
                    _ = _text.Append('[').Append(first).Append('+').Append(second).Append(']');
                }
            }

            _ = _text.Append('\n');
        }
    }

    private sealed class FailingStore : IRiftStore
    {
        private readonly InMemoryRiftStore _inner = new();

        public bool Fails { get; set; }

        public Guid? FailsFor { get; set; }

        public Task<RiftProgressRecord> LoadAsync(Guid characterId, CancellationToken ct = default) =>
            this.Fails || this.FailsFor == characterId
                ? Task.FromException<RiftProgressRecord>(new IOException("the store is down"))
                : _inner.LoadAsync(characterId, ct);

        public Task SaveAsync(Guid characterId, RiftProgressRecord progress, CancellationToken ct = default) =>
            _inner.SaveAsync(characterId, progress, ct);
    }
}

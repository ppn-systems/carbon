// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Carbon.Abstractions.Chat;
using Carbon.Abstractions.Persistence.Identity;
using Carbon.Abstractions.Social.Guilds;
using Carbon.Application.World.Players;
using Carbon.Contracts.Social.Notices;
using Carbon.Progression.Achievements;

namespace Carbon.Host.Tests;

/// <summary>
/// What guild wars did, as text: after every tick the statuses sent, the lines raised and where every player went, and at
/// each checkpoint the result rows (without their random id), renown, saved characters and deeds. Names stand for ids.
/// </summary>
internal sealed class GuildWarRecord : ISystemNoticeService
{
    private readonly GuildWarFixture _fixture;
    private readonly StringBuilder _text = new();
    private readonly List<string> _names = [];
    private readonly Dictionary<string, ulong> _connections = [];
    private readonly Dictionary<ulong, string> _byConnection = [];
    private readonly Dictionary<string, string> _places = [];
    private readonly Dictionary<ulong, Action<bool>> _offers = [];
    private readonly AchievementProbe _achievements = new();
    private int _statuses;
    private uint _lastOffer;

    public GuildWarRecord(GuildWarFixture fixture)
    {
        _fixture = fixture;
        this.Listen();
    }

    public string Text => _text.ToString();

    public ulong this[string name] => _connections[name];

    /// <summary>Attaches this record to the worlds; call again after a restart.</summary>
    public void Listen()
    {
        _fixture.Directory.Shared.Notices.Set(this);
        _fixture.Field.Shared.Achievements.Set(_achievements.Ledger);
    }

    public void Line(string text) => _ = _text.Append(text).Append('\n');

    public void Know(string name, ulong connection)
    {
        if (!_connections.ContainsKey(name))
        {
            _names.Add(name);
        }

        _connections[name] = connection;
        _byConnection[connection] = name;
    }

    public void Step(int ticks)
    {
        for (int i = 0; i < ticks; i++)
        {
            _fixture.Step(1);
            this.Observe();
        }
    }

    public void Answer(string name, bool accept)
    {
        if (!_offers.Remove(_connections[name], out Action<bool>? answer))
        {
            this.Line($"{name} has no line to answer");
            return;
        }

        this.Line($"{name} answers {accept}");
        answer(accept);
    }

    /// <summary>Writes what the wars left behind: rows, renown, saved characters and deeds.</summary>
    public async Task CheckpointAsync(string label)
    {
        this.Line($"== {label} (tick {_fixture.Field.CurrentTick}, wars {_fixture.Wars})");
        await _fixture.Directory.FlushDirtyPersistenceAsync().ConfigureAwait(true);
        Dictionary<Guid, string> tags = _fixture.Roster.Guilds.ToDictionary(guild => guild.Key, guild => guild.Value.Tag);
        foreach (GuildWarResultRecord row in await _fixture.Results.LoadResultsSinceAsync(0L).ConfigureAwait(true))
        {
            this.Line(string.Create(
                CultureInfo.InvariantCulture,
                $"row {Tag(tags, row.FirstGuildId)}-{Tag(tags, row.SecondGuildId)} at {row.EndedUnixMs} {row.FirstScore}:{row.SecondScore} renown {row.FirstRenown}:{row.SecondRenown}"));
        }

        foreach ((Guid guild, int renown) in _fixture.Roster.Renown.OrderBy(pair => Tag(tags, pair.Key), StringComparer.Ordinal))
        {
            this.Line($"renown {Tag(tags, guild)} {renown}");
        }

        foreach (string name in _names)
        {
            CharacterRecord saved = await _fixture.SavedAsync(_connections[name]).ConfigureAwait(true);
            uint wins = await _achievements.CountAsync(saved.Id, AchievementCounter.WarWins).ConfigureAwait(true);
            this.Line(string.Create(
                CultureInfo.InvariantCulture,
                $"saved {name} {saved.WorldId} {saved.PositionX},{saved.PositionY} hp {saved.CurrentHealth} mana {saved.CurrentMana} stamina {saved.CurrentStamina} effects '{saved.StatusEffects}' wins {wins}"));
        }
    }

    public string NameOf(ulong connection) => _byConnection.GetValueOrDefault(connection, "?");

    public void Notify(ulong connectionId, SystemNoticeKind kind, params string[] args) =>
        this.Line($"notice {this.NameOf(connectionId)} {kind} {string.Join(',', args)}");

    public void Announce(string text) => this.Line($"announce {text}");

    public uint Offer(ulong connectionId, SystemNoticeKind kind, TimeSpan lifetime, Action<bool> onAnswer, params string[] args)
    {
        _offers[connectionId] = onAnswer;
        this.Line($"offer {_fixture.Field.CurrentTick} {this.NameOf(connectionId)} {kind} {lifetime.TotalSeconds.ToString(CultureInfo.InvariantCulture)}s {string.Join(',', args)}");
        return ++_lastOffer;
    }

    private static string Tag(Dictionary<Guid, string> tags, Guid guild) => tags.GetValueOrDefault(guild, "gone");

    private void Observe()
    {
        ulong tick = _fixture.Field.CurrentTick;
        for (; _statuses < _fixture.Sink.GuildWarStatuses.Count; _statuses++)
        {
            (ulong connection, Carbon.Abstractions.World.Snapshots.Combat.GuildWarStatusSnapshot status) = _fixture.Sink.GuildWarStatuses[_statuses];
            this.Line(string.Create(CultureInfo.InvariantCulture, $"status {tick} {this.NameOf(connection)} {status}"));
        }

        foreach (string name in _names)
        {
            string place = this.Place(_connections[name]);
            if (_places.GetValueOrDefault(name) != place)
            {
                _places[name] = place;
                this.Line($"at {tick} {name} {place}");
            }
        }
    }

    // Where a player is, and what a war changes about them.
    private string Place(ulong connection)
    {
        if (!_fixture.WorldOf(connection).Players.TryGetByConnection(connection, out PlayerState? state))
        {
            return "gone";
        }

        System.Numerics.Vector2 at = _fixture.WorldOf(connection).Simulation.Entities.GetTransform(state.Entity).Position;
        float health = _fixture.WorldOf(connection).Simulation.Entities.GetHealth(state.Entity).Current;
        string bout = state.Bout is { } fight ? $"fighting {fight.IsFighting} foes {fight.OpponentCount}" : "free";
        return string.Create(
            CultureInfo.InvariantCulture,
            $"{_fixture.WorldOf(connection).WorldId} {at.X:0.#},{at.Y:0.#} hp {health:0.#} safe {state.IsProtected(_fixture.WorldOf(connection).CurrentTick)} {bout}");
    }
}

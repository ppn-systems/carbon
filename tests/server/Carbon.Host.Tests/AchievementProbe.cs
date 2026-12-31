// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Carbon.Abstractions.Achievements;
using Carbon.Abstractions.Chat;
using Carbon.Abstractions.Persistence.Progression;
using Carbon.Abstractions.Social.Guilds;
using Carbon.Application.Achievements;
using Carbon.Application.Achievements.State;
using Carbon.Contracts.Adventures.Achievements;
using Carbon.Contracts.Social.Notices;
using Carbon.Progression.Achievements;
using Carbon.Testing;

namespace Carbon.Host.Tests;

/// <summary>A real ledger and its parts over an in-memory store, recording what it sends, to attach to a test world (ADR-108).</summary>
internal sealed class AchievementProbe : IAchievementOutboundSink, ISystemNoticeService
{
    public AchievementProbe(AchievementStore? store = null, IAchievementHistory? history = null, IGuildChannel? guild = null)
    {
        this.Store = store ?? TestWorld.EphemeralDatabase.Achievements;
        AchievementBook book = new(AchievementCatalog.Embedded);
        AchievementAnnouncer announcer = new(this, this, guild);
        this.Storage = new AchievementStorage(book, announcer, AchievementCatalog.Embedded, this.Store, history);
        this.Ledger = new AchievementLedger(book, this.Storage, announcer, static power => (int)(power / 100UL));
    }

    public AchievementStore Store { get; }

    public AchievementLedger Ledger { get; }

    public AchievementStorage Storage { get; }

    public List<(ulong Connection, AchievementResult Result, string Title, uint[] Counters, string[] Earned)> Statuses { get; } = [];

    public List<(ulong[] Connections, bool Replace, string[] Names, string[] Titles)> Titles { get; } = [];

    public List<(ulong Connection, SystemNoticeKind Kind, string[] Args)> Notices { get; } = [];

    /// <summary>Gets everything sent, one line per message, in the order it was sent.</summary>
    public List<string> Sent { get; } = [];

    /// <summary>Saves and returns the stored counter of a character.</summary>
    public async Task<uint> CountAsync(Guid characterId, AchievementCounter counter)
    {
        await this.Storage.FlushAsync().ConfigureAwait(false);
        CharacterAchievementRecord? record = await this.Store.LoadAsync(characterId).ConfigureAwait(false);
        string prefix = counter.ToString() + "=";
        string? pair = record?.Counters.Split(';').FirstOrDefault(p => p.StartsWith(prefix, StringComparison.Ordinal));
        return pair is null ? 0U : uint.Parse(pair.AsSpan(prefix.Length), CultureInfo.InvariantCulture);
    }

    public void SendAchievementsChangedEvent(ulong connectionId, AchievementResult result, string titleId, uint[] counters, string[] earnedIds)
    {
        this.Statuses.Add((connectionId, result, titleId, counters, earnedIds));
        this.Sent.Add($"status {connectionId} {result} title={titleId}");
    }

    public void SendPlayerTitles(ReadOnlySpan<ulong> connectionIds, bool replace, PlayerTitleWire[] titles)
    {
        string[] names = [.. titles.Select(static t => t.Name)];
        string[] titleIds = [.. titles.Select(static t => t.TitleId)];
        this.Titles.Add((connectionIds.ToArray(), replace, names, titleIds));
        this.Sent.Add($"titles {string.Join(',', connectionIds.ToArray())} replace={replace} {string.Join(',', names)}={string.Join(',', titleIds)}");
    }

    public void Notify(ulong connectionId, SystemNoticeKind kind, params string[] args)
    {
        this.Notices.Add((connectionId, kind, args));
        this.Sent.Add($"notice {connectionId} {kind} {string.Join(',', args)}");
    }

    public uint Offer(ulong connectionId, SystemNoticeKind kind, TimeSpan lifetime, Action<bool> answer, params string[] args) =>
        throw new NotSupportedException("Achievements make no offers.");

    public void Announce(string text) => throw new NotSupportedException("Achievements make no announcements.");
}

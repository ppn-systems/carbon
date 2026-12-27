// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Carbon.Abstractions.Achievements;
using Carbon.Abstractions.Auction;
using Carbon.Abstractions.Mail;
using Carbon.Abstractions.Social;
using Carbon.Contracts.Adventures.Achievements;
using Carbon.Contracts.Items.Auctions;
using Carbon.Contracts.Items.Mail;
using Carbon.Contracts.Social.Parties;

namespace Carbon.Host.Tests.ScriptedRun;

/// <summary>
/// Writes what the services beside the world send into the same transcript. A service answers from a background thread
/// while a tick writes, so its messages are held until the script writes them out, once the request is answered. The auction
/// house and the mail draw their ids at random, so an id is written as the order in which it was first seen.
/// </summary>
internal sealed class ServiceTranscriptSink(TranscriptSink text)
    : IAuctionOutboundSink, IMailOutboundSink, ISocialOutboundSink, IPartyOutboundSink, IAchievementOutboundSink
{
    private readonly Dictionary<long, int> _ids = [];
    private readonly Queue<(string Label, object?[] Values)> _held = new();
    private readonly Lock _gate = new();

    /// <summary>Writes the held messages in the order they were sent.</summary>
    public void Flush()
    {
        lock (_gate)
        {
            while (_held.TryDequeue(out (string Label, object?[] Values) line))
            {
                text.Note(line.Label, line.Values);
            }
        }
    }

    /// <summary>Queues a line behind the messages sent before it.</summary>
    public void Hold(string label, params object?[] values)
    {
        lock (_gate)
        {
            _held.Enqueue((label, values));
        }
    }

    public void SendListAuctionsReply(ulong connectionId, int page, AuctionSearchResult result, Guid viewerAccount, long nowUnixMs) =>
        this.Hold(nameof(SendListAuctionsReply), connectionId, page, result.Total, this.Listings(result.Listings), viewerAccount, nowUnixMs);

    public void SendOwnAuctionsChangedEvent(ulong connectionId, AuctionOwnView view) =>
        this.Hold(
            nameof(SendOwnAuctionsChangedEvent),
            connectionId,
            view with { Listings = this.Listings(view.Listings), Claims = [.. view.Claims.Select(c => c with { ListingId = this.Ordinal(c.ListingId) })] });

    public void SendAuctionResultEvent(ulong connectionId, AuctionRequestKind request, AuctionResultCode result, long id) =>
        this.Hold(nameof(SendAuctionResultEvent), connectionId, request, result, this.Ordinal(id));

    public void SendListMailReply(ulong connectionId, int page, MailInbox inbox, MailPostageTerms terms, long nowUnixMs) =>
        this.Hold(
            nameof(SendListMailReply),
            connectionId,
            page,
            inbox with { Mails = [.. inbox.Mails.Select(m => m with { MailId = this.Ordinal(m.MailId) })] },
            terms,
            nowUnixMs);

    public void SendMailNoticeEvent(ulong connectionId, MailRequestKind request, MailResultCode result, long mailId, int unread) =>
        this.Hold(nameof(SendMailNoticeEvent), connectionId, request, result, this.Ordinal(mailId), unread);

    public void SendFriendListChangedEvent(ulong connectionId, FriendListView view) => this.Hold(nameof(SendFriendListChangedEvent), connectionId, view);

    public void SendFriendPresenceChangedEvent(
        ReadOnlySpan<ulong> recipientConnectionIds, string name, bool online, ulong power, byte classId, long lastOnlineUnixSeconds) =>
        this.Hold(nameof(SendFriendPresenceChangedEvent), recipientConnectionIds.ToArray(), name, online, power, classId, lastOnlineUnixSeconds);

    public void SendGuildChangedEvent(ulong connectionId, GuildInfoView info) => this.Hold(nameof(SendGuildChangedEvent), connectionId, info);

    public void SendGuildTags(ReadOnlySpan<ulong> recipientConnectionIds, bool replace, string[] names, string[] tags) =>
        this.Hold(nameof(SendGuildTags), recipientConnectionIds.ToArray(), replace, names, tags);

    public void SendGuildDirectory(ulong connectionId, GuildDirectoryView view) => this.Hold(nameof(SendGuildDirectory), connectionId, view);

    public void SendGuildApplications(ReadOnlySpan<ulong> recipientConnectionIds, GuildApplicationsView view) =>
        this.Hold(nameof(SendGuildApplications), recipientConnectionIds.ToArray(), view);

    public void SendGuildVaultChangedEvent(ulong connectionId, GuildVaultView view) => this.Hold(nameof(SendGuildVaultChangedEvent), connectionId, view);

    public void SendGuildVaultLogChangedEvent(ulong connectionId, IReadOnlyList<GuildVaultLogEntry> lines) =>
        this.Hold(nameof(SendGuildVaultLogChangedEvent), connectionId, lines);

    public void SendPartyPingedEvent(ReadOnlySpan<ulong> recipientConnectionIds, string senderName, int tileX, int tileY, PartyPingKind kind) =>
        this.Hold(nameof(SendPartyPingedEvent), recipientConnectionIds.ToArray(), senderName, tileX, tileY, kind);

    public void SendPartyChangedEvent(ulong connectionId, PartyStatusView view) => this.Hold(nameof(SendPartyChangedEvent), connectionId, view);

    public void SendPartyVitalsChangedEvent(ReadOnlySpan<ulong> recipientConnectionIds, byte slot, in PartyVitalsSnapshot vitals) =>
        this.Hold(nameof(SendPartyVitalsChangedEvent), recipientConnectionIds.ToArray(), slot, vitals);

    public void SendAchievementsChangedEvent(
        ulong connectionId, bool isReply, AchievementResult result, string titleId, uint[] counters, string[] earnedIds) =>
        this.Hold(nameof(SendAchievementsChangedEvent), connectionId, isReply, result, titleId, counters, earnedIds);

    public void SendPlayerTitles(ReadOnlySpan<ulong> connectionIds, bool replace, string[] names, string[] titleIds) =>
        this.Hold(nameof(SendPlayerTitles), connectionIds.ToArray(), replace, names, titleIds);

    private AuctionListingRecord[] Listings(IReadOnlyList<AuctionListingRecord> listings) =>
        [.. listings.Select(l => l with { ListingId = this.Ordinal(l.ListingId) })];

    private int Ordinal(long id)
    {
        if (id == 0L)
        {
            return 0;
        }

        lock (_gate)
        {
            if (!_ids.TryGetValue(id, out int ordinal))
            {
                _ids[id] = ordinal = _ids.Count + 1;
            }

            return ordinal;
        }
    }
}

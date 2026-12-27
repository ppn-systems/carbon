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

    public void SendAuctionPage(ulong connectionId, int page, AuctionSearchResult result, Guid viewerAccount, long nowUnixMs) =>
        this.Hold(nameof(SendAuctionPage), connectionId, page, result.Total, this.Listings(result.Listings), viewerAccount, nowUnixMs);

    public void SendAuctionOwnStatus(ulong connectionId, AuctionOwnView view) =>
        this.Hold(
            nameof(SendAuctionOwnStatus),
            connectionId,
            view with { Listings = this.Listings(view.Listings), Claims = [.. view.Claims.Select(c => c with { ListingId = this.Ordinal(c.ListingId) })] });

    public void SendAuctionResult(ulong connectionId, AuctionRequestKind request, AuctionResultCode result, long id) =>
        this.Hold(nameof(SendAuctionResult), connectionId, request, result, this.Ordinal(id));

    public void SendMailPage(ulong connectionId, int page, MailInbox inbox, MailPostageTerms terms, long nowUnixMs) =>
        this.Hold(
            nameof(SendMailPage),
            connectionId,
            page,
            inbox with { Mails = [.. inbox.Mails.Select(m => m with { MailId = this.Ordinal(m.MailId) })] },
            terms,
            nowUnixMs);

    public void SendMailNotice(ulong connectionId, MailRequestKind request, MailResultCode result, long mailId, int unread) =>
        this.Hold(nameof(SendMailNotice), connectionId, request, result, this.Ordinal(mailId), unread);

    public void SendFriendList(ulong connectionId, FriendListView view) => this.Hold(nameof(SendFriendList), connectionId, view);

    public void SendFriendPresence(
        ReadOnlySpan<ulong> recipientConnectionIds, string name, bool online, ulong power, byte classId, long lastOnlineUnixSeconds) =>
        this.Hold(nameof(SendFriendPresence), recipientConnectionIds.ToArray(), name, online, power, classId, lastOnlineUnixSeconds);

    public void SendGuildInfo(ulong connectionId, GuildInfoView info) => this.Hold(nameof(SendGuildInfo), connectionId, info);

    public void SendGuildTags(ReadOnlySpan<ulong> recipientConnectionIds, bool replace, string[] names, string[] tags) =>
        this.Hold(nameof(SendGuildTags), recipientConnectionIds.ToArray(), replace, names, tags);

    public void SendGuildDirectory(ulong connectionId, GuildDirectoryView view) => this.Hold(nameof(SendGuildDirectory), connectionId, view);

    public void SendGuildApplications(ReadOnlySpan<ulong> recipientConnectionIds, GuildApplicationsView view) =>
        this.Hold(nameof(SendGuildApplications), recipientConnectionIds.ToArray(), view);

    public void SendGuildVaultStatus(ulong connectionId, GuildVaultView view) => this.Hold(nameof(SendGuildVaultStatus), connectionId, view);

    public void SendGuildVaultLog(ulong connectionId, IReadOnlyList<GuildVaultLogEntry> lines) =>
        this.Hold(nameof(SendGuildVaultLog), connectionId, lines);

    public void SendPartyPing(ReadOnlySpan<ulong> recipientConnectionIds, string senderName, int tileX, int tileY, PartyPingKind kind) =>
        this.Hold(nameof(SendPartyPing), recipientConnectionIds.ToArray(), senderName, tileX, tileY, kind);

    public void SendPartyStatus(ulong connectionId, PartyStatusView view) => this.Hold(nameof(SendPartyStatus), connectionId, view);

    public void SendPartyVitals(ReadOnlySpan<ulong> recipientConnectionIds, byte slot, in PartyVitalsSnapshot vitals) =>
        this.Hold(nameof(SendPartyVitals), recipientConnectionIds.ToArray(), slot, vitals);

    public void SendAchievementStatus(
        ulong connectionId, bool isReply, AchievementResult result, string titleId, uint[] counters, string[] earnedIds) =>
        this.Hold(nameof(SendAchievementStatus), connectionId, isReply, result, titleId, counters, earnedIds);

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

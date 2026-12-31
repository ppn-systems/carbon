// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Abstractions.Chat;
using Carbon.Abstractions.Social.Guilds;
using Carbon.Abstractions.Social.Parties;
using Carbon.Abstractions.World;
using Carbon.Abstractions.World.Commerce;
using Carbon.Application.Chat.Moderation;
using Carbon.Application.Chat.Notices;
using Carbon.Application.Chat.RateLimiting;
using Carbon.Application.Chat.Routing;
using Carbon.Application.Data.Stores.Social;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Carbon.Application.Chat;

/// <summary>
/// Builds the parts of server chat (ADR-058) over one roster. Guilds and parties need the notices and block lists, and
/// the router needs their recipients, so the router is made last, by <see cref="Router"/>.
/// </summary>
public sealed class ChatParts
{
    private readonly ChatRules _rules;
    private readonly ChatToll _toll;
    private readonly ChatAudience _audience;
    private readonly ChatEvidenceLog? _evidence;

    /// <summary>Initializes a new instance of the <see cref="ChatParts"/> class.</summary>
    /// <param name="rules">Chat rules.</param>
    /// <param name="sink">Outbound chat sink.</param>
    /// <param name="store">Saved block lists and mutes, or <see langword="null"/> to keep them in memory only.</param>
    /// <param name="time">Clock (tests pass a fake).</param>
    /// <param name="logger">Store failures.</param>
    /// <param name="fees">Charges the World line's diamond fee (the world); <see langword="null"/> makes World free.</param>
    /// <param name="evidence">Keeps the recent lines for <c>/report</c>; <see langword="null"/> keeps none.</param>
    public ChatParts(
        ChatRules rules,
        IChatOutboundSink sink,
        ChatModerationStore? store,
        TimeProvider? time = null,
        ILogger? logger = null,
        IDiamondFeeCollector? fees = null,
        ChatEvidenceLog? evidence = null)
    {
        _rules = rules ?? throw new ArgumentNullException(nameof(rules));
        ArgumentNullException.ThrowIfNull(sink);
        _evidence = evidence;
        time ??= TimeProvider.System;
        logger ??= NullLogger.Instance;

        this.Roster = new ChatRoster();
        ChatOffers offers = new(time);
        this.Notices = new SystemNotices(this.Roster, offers, sink);
        this.Answers = new OfferAnswers(offers, this.Notices, logger);
        BlockedListPublisher publisher = new(this.Roster, sink);
        ChatModerationBook moderation = new(store, time, logger, publisher.Publish);
        this.BlockLists = new ChatBlockLists(this.Roster, moderation, publisher, this.Notices);
        this.Moderation = new ChatModerationReader(moderation);
        this.Moderator = new ChatModerator(this.Roster, moderation, sink, time);
        _toll = new ChatToll(rules, moderation, this.Notices, fees, time);
        _audience = new ChatAudience(this.Roster, sink);
        this.Presence = new ChatPresence(this.Roster, moderation, publisher, sink, _toll.WorldFee, evidence);
    }

    /// <summary>Gets the online players.</summary>
    public ChatRoster Roster { get; }

    /// <summary>Gets what keeps the roster.</summary>
    public ChatPresence Presence { get; }

    /// <summary>Gets the system lines.</summary>
    public SystemNotices Notices { get; }

    /// <summary>Gets the answers to offers.</summary>
    public OfferAnswers Answers { get; }

    /// <summary>Gets the block lists.</summary>
    public ChatBlockLists BlockLists { get; }

    /// <summary>Gets each character's block list and mute, for what judges by them outside chat.</summary>
    public ChatModerationReader Moderation { get; }

    /// <summary>Gets the operator's tools.</summary>
    public ChatModerator Moderator { get; }

    /// <summary>Makes the router of chat lines.</summary>
    /// <param name="nearby">Nearby player lookup (the world).</param>
    /// <param name="guild">The Guild channel's recipients (ADR-060); without one a Guild line answers <c>GuildUnavailable</c>.</param>
    /// <param name="party">The Party channel's recipients (ADR-101); without one a Party line is refused.</param>
    public ChatRouter Router(INearbyPlayerQuery nearby, IGuildChannel? guild = null, IPartyChannel? party = null) =>
        new(
            _rules, this.Roster, this.Notices, _toll,
            new ChatAddressing(this.Roster, this.Notices, guild, party),
            new ChatDelivery(_audience, nearby, _evidence, _rules.NearbyRadius));
}

// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Abstractions.Achievements;
using Carbon.Abstractions.Auction;
using Carbon.Abstractions.Mail;
using Carbon.Abstractions.Social;
using Carbon.Abstractions.Social.Parties;

namespace Carbon.Hosting.Composition.Community;

/// <summary>The services around the worlds that players' packets reach.</summary>
internal sealed record CommunityParts(
    ChatRequestPorts Chat,
    ISocialService Social,
    IPartyService Party,
    IPartyPingService PartyPings,
    IAuctionService Auction,
    IMailService Mail,
    IAchievementService Achievements);

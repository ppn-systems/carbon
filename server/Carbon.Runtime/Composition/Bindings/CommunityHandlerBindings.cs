// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Handlers.Economy;
using Carbon.Handlers.Social;
using Carbon.Runtime.Composition.Community;
using Carbon.Runtime.Networking;
using Nalix.Hosting;

namespace Carbon.Runtime.Composition.Bindings;

/// <summary>Maps what reaches the services around the worlds.</summary>
internal static class CommunityHandlerBindings
{
    public static INetworkApplicationBuilder Map(
        INetworkApplicationBuilder builder,
        CommunityParts community,
        WorldPorts ports,
        SessionTransportRegistry transports) =>
        builder
            .MapHandlers(() => new ChatHandlers(community.Chat.Lines, community.Chat.Blocks, community.Chat.Offers, transports))
            .MapHandlers(() => new FriendHandlers(community.Social, transports))
            .MapHandlers(() => new GuildHandlers(community.Social, transports))
            .MapHandlers(() => new GuildVaultHandlers(community.Social, transports))
            .MapHandlers(() => new GuildWarHandlers(transports, ports.GuildWars))
            .MapHandlers(() => new AchievementHandlers(community.Achievements, transports))
            .MapHandlers(() => new MailHandlers(community.Mail, transports))
            .MapHandlers(() => new PartyHandlers(community.Party, community.PartyPings, transports))
            .MapHandlers(() => new AuctionHandlers(community.Auction, transports));
}

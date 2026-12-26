// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Handlers.Items;
using Carbon.Application.World;
using Carbon.Handlers.Chat;
using Carbon.Handlers.Social;
using Carbon.Host.Networking;
using Nalix.Hosting;

namespace Carbon.Host.Composition;

/// <summary>Maps what reaches the services around the worlds.</summary>
internal static class CommunityHandlerBindings
{
    public static INetworkApplicationBuilder Map(
        INetworkApplicationBuilder builder,
        CommunityParts community,
        WorldPorts ports,
        WorldDirectory world,
        SessionTransportRegistry transports) =>
        builder
            .MapHandlers(() => new ChatHandlers(community.Chat.Lines, community.Chat.Blocks, community.Chat.Offers, transports))
            .MapHandlers(() => new SocialHandlers(community.Social, transports, ports.GuildWars))
            .MapHandlers(() => new AchievementHandlers(world, transports))
            .MapHandlers(() => new MailHandlers(community.Mail, transports))
            .MapHandlers(() => new PartyHandlers(community.Party, transports))
            .MapHandlers(() => new AuctionHandlers(community.Auction, transports));
}

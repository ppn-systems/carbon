// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Threading.Tasks;
using Carbon.Abstractions.Commands;
using Carbon.Application.Achievements;
using Carbon.Application.Auction;
using Carbon.Application.Chat;
using Carbon.Application.Mail;
using Carbon.Application.Mail.Delivery;
using Carbon.Application.Parties;
using Carbon.Application.Social;
using Carbon.Application.World;
using Carbon.Runtime.Composition.Parts;
using Carbon.Runtime.Composition.Runtime;
using Carbon.Runtime.Networking.Sinks.Economy;
using Carbon.Runtime.Networking.Sinks.Social;
using Microsoft.Extensions.Logging;

namespace Carbon.Runtime.Composition.Steps;

/// <summary>Builds the services around the worlds in the order they need each other and fills the worlds' late slots.</summary>
internal static class CommunityStep
{
    /// <summary>Creates the services. The caller closes what comes back.</summary>
    public static async Task<ServerCommunity> CreateAsync(ServerContent content, ServerStores stores, ServerWorlds worlds, ILogger logger)
    {
        ServerChat chat = ChatStep.Create(content, stores, worlds, logger);
        SocialParts social = await SocialStep.CreateAsync(stores, worlds, chat.Parts, logger).ConfigureAwait(false);
        bool ready = false;
        try
        {
            PartyParts party = PartyStep.Create(worlds, chat.Parts);
            AuctionService auction = Auction(stores, worlds, logger);
            AchievementLedger achievements = AchievementStep.Create(content, stores, worlds, chat.Parts, social, logger);
            MailService mail = Mail(content, stores, worlds, chat.Parts, logger);

            worlds.Shared.Notices.Set(chat.Parts.Notices);
            worlds.Shared.BlockList.Set(chat.Parts.BlockLists);
            ChatRouter router = chat.Parts.Router(worlds.Directory.SendersChat, social.GuildChannel, party.Roster);
            worlds.Shared.Presence.Set(new PlayerPresenceFanout(chat.Parts.Presence, social.Presence, achievements, party.Presence));

            ServerCommunity community = new()
            {
                Chat = chat.Parts,
                Evidence = chat.Evidence,
                Router = router,
                Social = social,
                Party = party,
                Auction = auction,
                Mail = mail,
                Achievements = achievements,
                Modding = HostModdingComposition.Create(
                    content, worlds.Directory, chat.Parts.Notices, worlds.Wire.Sinks.Commands, worlds.Entropy, logger),
            };
            ready = true;
            return community;
        }
        finally
        {
            if (!ready)
            {
                social.Dispose();
            }
        }
    }

    // ADR-086: the auction house keeps its state in the store; only its world steps run on the tick.
    private static AuctionService Auction(ServerStores stores, ServerWorlds worlds, ILogger logger)
    {
        WorldDirectory world = worlds.Directory;
        return new AuctionService(
            stores.Database.Auction,
            world.AuctionSteps,
            new AuctionOutboundSink(worlds.Wire.Sender),
            () => world.DefaultWorld.Features.Tables.AuctionTerms,
            logger);
    }

    // ADR-110: letters live in the store; only their world steps run on the tick.
    private static MailService Mail(ServerContent content, ServerStores stores, ServerWorlds worlds, ChatParts chat, ILogger logger)
    {
        WorldDirectory world = worlds.Directory;
        MailService mail = new(
            stores.Database.Mail,
            world.MailSteps,
            new MailPost(
                new MailOutboundSink(worlds.Wire.Sender),
                name => chat.Roster.TryFindOnlinePlayer(name, out OnlinePlayerEntry found) ? found.ConnectionId : 0UL),
            new MailChatRules(chat.Moderation, content.ChatRules.MaskedWords),
            () => world.DefaultWorld.Features.Tables.MailTerms,
            logger);
        worlds.Shared.SystemMail.Set(mail.Letters);
        return mail;
    }
}

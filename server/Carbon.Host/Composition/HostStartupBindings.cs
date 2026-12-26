// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using Carbon.Abstractions.Auction;
using Carbon.Abstractions.Mail;
using Carbon.Abstractions.Commands;
using Carbon.Abstractions.Identity;
using Carbon.Abstractions.Permissions;
using Carbon.Abstractions.Social;
using Carbon.Application.World;
using Carbon.Handlers.Fishing;
using Carbon.Handlers.Duels;
using Carbon.Handlers.Bounties;
using Carbon.Handlers.PlayerTrade;
using Carbon.Handlers.Storage;
using Carbon.Handlers.Smelting;
using Carbon.Handlers.Traders;
using Carbon.Handlers.LuckyWheel;
using Carbon.Handlers.Harvest;
using Carbon.Handlers.Shrines;
using Carbon.Handlers.Farming;
using Carbon.Handlers.Pets;
using Carbon.Handlers.Seasons;
using Carbon.Handlers.Quests;
using Carbon.Handlers.Treasure;
using Carbon.Handlers.Commands;
using Carbon.Handlers.Configuration;
using Carbon.Handlers.Entities;
using Carbon.Handlers.Progression;
using Carbon.Handlers.Survival;
using Carbon.Handlers.Identity;
using Carbon.Handlers.Items;
using Carbon.Handlers.Creative;
using Carbon.Handlers.Rift;
using Carbon.Handlers.Tower;
using Carbon.Handlers.Maps;
using Carbon.Handlers.Social;
using Carbon.Host.Networking;
using Carbon.Infrastructure.Config;
using Carbon.Infrastructure.Configuration;
using Microsoft.Extensions.Logging;
using Nalix.Abstractions.Networking;
using Nalix.Framework.Injection;
using Nalix.Abstractions.Middleware;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Hosting;
using Nalix.Hosting.Protocols;
using Nalix.Network.Options;
using Nalix.Runtime.Middleware.Standard;
using Carbon.Handlers.Chat;
using Carbon.Application.Commands.Orders;

namespace Carbon.Host.Composition;

/// <summary>
/// Registers Nalix packet handlers, middleware, and network protocol bindings for <see cref="Startup"/> (SRP).
/// </summary>
internal static class HostStartupBindings
{
    internal static INetworkApplicationBuilder RegisterHandlers(
        INetworkApplicationBuilder builder,
        bool loopbackOnly,
        AccountServices accounts,
        WorldDirectory world,
        WorldPorts ports,
        SessionTransportRegistry transportRegistry,
        GameConfigStore configStore,
        ILogger logger,
        ChatRequestPorts? chat,
        ISocialService? social,
        IConnectionRoleTracker? roleTracker,
        ICommandDispatcher? commandDispatcher,
        IOnlinePlayerRoster? commandRoster,
        IAuctionService? auction,
        IPartyService? party = null,
        IMailService? mail = null,
        IPasswordChangeService? passwords = null,
        IPacketMiddleware<IPacket>? probe = null,
        ICommandAnswerPort? commandAnswers = null,
        CancellationToken shutdownToken = default)
    {
        LoopbackRule loopback = new(loopbackOnly);
        static IConnectionGroupRegistry? Groups() => InstanceManager.Instance.GetExistingInstance<IConnectionGroupRegistry>();
        SignInCompletion completion = new(world, configStore, roleTracker, Groups);
        builder = builder
            .MapHandlers(() => new SignInHandlers(accounts.SignIn, accounts.Registration, world, transportRegistry, completion, loopback, roleTracker, commandDispatcher, Groups))
            .MapHandlers(() => new RememberTokenHandlers(accounts.RememberTokens, loopback))
            .MapHandlers(() => new PasswordHandlers(transportRegistry, passwords))
            .MapHandlers(() => new ProfileStatusHandlers(accounts.Registration, world, loopback))
            .MapHandlers(() => new CharacterHandlers(accounts.Characters, world, transportRegistry, roleTracker, commandDispatcher, world, new SupersededSessionCloser(transportRegistry, logger).Dismiss))
            .MapHandlers(() => new ConfigHandlers(configStore))
            .MapHandlers(() => new ChunkHandlers(ports.Chunks, ports.Farming, transportRegistry))
            .MapHandlers(() => new BuildingHandlers(ports.Building, ports.BuildRights, transportRegistry))
            .MapHandlers(() => new TravelHandlers(ports.Travel, transportRegistry, world, visibility: world))
            .MapHandlers(() => new MovementHandlers(ports.Input, transportRegistry))
            .MapHandlers(() => new ProgressionHandlers(ports.Progression, transportRegistry))
            .MapHandlers(() => new SurvivalHandlers(ports.Survival, transportRegistry))
            .MapHandlers(() => new InventoryHandlers(ports.Inventory, transportRegistry))
            .MapHandlers(() => new ForgeHandlers(ports.Forge, transportRegistry))
            .MapHandlers(() => new CreativeHandlers(ports.Creative, transportRegistry))
            .MapHandlers(() => new RiftHandlers(ports.Rift, transportRegistry))
            .MapHandlers(() => new TowerHandlers(ports.Tower, transportRegistry))
            .MapHandlers(() => new FishingHandlers(ports.Fishing, transportRegistry))
            .MapHandlers(() => new DuelHandlers(ports.Duels, transportRegistry))
            .MapHandlers(() => new BountyHandlers(ports.Bounties, transportRegistry))
            .MapHandlers(() => new PlayerTradeHandlers(ports.PlayerTrade, transportRegistry))
            .MapHandlers(() => new ChestHandlers(ports.Storage, transportRegistry))
            .MapHandlers(() => new FurnaceHandlers(ports.Smelting, transportRegistry))
            .MapHandlers(() => new TraderHandlers(ports.Trade, transportRegistry))
            .MapHandlers(() => new LuckyWheelHandlers(ports.LuckyWheel, transportRegistry))
            .MapHandlers(() => new HarvestHandlers(ports.Harvest, transportRegistry))
            .MapHandlers(() => new ShrineHandlers(ports.Shrines, transportRegistry))
            .MapHandlers(() => new FarmHandlers(ports.Farming, transportRegistry))
            .MapHandlers(() => new PetHandlers(ports.Pets, transportRegistry))
            .MapHandlers(() => new SeasonHandlers(ports.Seasons, transportRegistry))
            .MapHandlers(() => new QuestHandlers(ports.Quests, transportRegistry))
            .MapHandlers(() => new TreasureHandlers(ports.Treasure, transportRegistry))
            .ConfigureDispatchOptions(o =>
            {
                _ = o.WithMiddleware(new PermissionMiddleware())
                     .WithMiddleware(new RateLimitMiddleware())
                     .WithMiddleware(new TimeoutMiddleware())
                     .WithErrorHandling((ex, opcode) =>
                         logger.LogError(ex, "Dispatch error on opcode 0x{Opcode:X4}", opcode));
                if (probe is not null)
                {
                    _ = o.WithMiddleware(probe);
                }
            });

        if (chat is not null)
        {
            builder = builder.MapHandlers(() => new ChatHandlers(chat.Lines, chat.Blocks, chat.Offers, transportRegistry));
        }

        if (social is not null)
        {
            builder = builder.MapHandlers(() => new SocialHandlers(social, transportRegistry, ports.GuildWars));
            builder = builder.MapHandlers(() => new AchievementHandlers(world, transportRegistry));
        }

        if (mail is not null)
        {
            builder = builder.MapHandlers(() => new MailHandlers(mail, transportRegistry));
        }

        if (party is not null)
        {
            builder = builder.MapHandlers(() => new PartyHandlers(party, transportRegistry));
        }

        if (auction is not null)
        {
            builder = builder.MapHandlers(() => new AuctionHandlers(auction, transportRegistry));
        }

        if (commandDispatcher is not null && roleTracker is not null && commandRoster is not null)
        {
            ArgumentNullException.ThrowIfNull(commandAnswers);
            CommandAnswerDelivery delivery = new(commandAnswers, () => world.CurrentTick, logger);
            CommandOrders orders = new(commandDispatcher, delivery, logger, shutdownToken);
            builder = builder.MapHandlers(() => new CommandHandlers(orders, commandAnswers, roleTracker, commandRoster, transportRegistry, () => world.CurrentTick));
        }

        return builder;
    }

    internal static INetworkApplicationBuilder BindTransports(IProtocolBindingBuilder tcpBinding, ListenerSettings listeners)
    {
        if (listeners.TcpPort is ushort tcpPort)
        {
            tcpBinding = tcpBinding.OnPort(tcpPort);
        }

        INetworkApplicationBuilder builder = tcpBinding.Bind()
            .MapDatagram<DefaultProtocol>()
                .OnPort(listeners.UdpPort)
                .Bind();

        if (!listeners.ListensOnWebSocket)
        {
            return builder;
        }

        if (listeners.WebSocketHost is { Length: > 0 } wsHost)
        {
            builder = builder.Configure<NetworkWebSocketOptions>(o => o.Host = wsHost);
        }

        IWebSocketBindingBuilder wsBinding = builder.MapWebSocket<DefaultProtocol>();
        if (listeners.WebSocketPort is ushort wsPort)
        {
            wsBinding = wsBinding.OnPort(wsPort);
        }

        if (listeners.WebSocketPath is { Length: > 0 } wsPath)
        {
            wsBinding = wsBinding.WithPath(wsPath);
        }

        return wsBinding.Bind();
    }
}

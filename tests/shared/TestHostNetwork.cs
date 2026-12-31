// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Threading;
using Carbon.Abstractions.Achievements;
using Carbon.Abstractions.Auction;
using Carbon.Abstractions.Chat;
using Carbon.Abstractions.Commands;
using Carbon.Abstractions.Identity;
using Carbon.Abstractions.Mail;
using Carbon.Abstractions.Permissions;
using Carbon.Abstractions.Social;
using Carbon.Abstractions.Social.Parties;
using Carbon.Application.Identity.Guests;
using Carbon.Application.Permissions;
using Carbon.Application.World;
using Carbon.Host;
using Carbon.Host.Composition.Accounts;
using Carbon.Host.Composition.Commands;
using Carbon.Host.Composition.Community;
using Carbon.Host.Composition.Network;
using Carbon.Host.Composition.Runtime;
using Carbon.Host.Configuration;
using Carbon.Host.Networking;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Nalix.Abstractions.Middleware;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Hosting;

namespace Carbon.Testing;

/// <summary>
/// The host's network app for a test: the test names the parts it is about and the others are stand-ins that answer
/// nothing.
/// </summary>
internal sealed record TestHostNetwork(
    global::Carbon.Host.Launch.Settings.ListenerSettings Listeners,
    AccountServices Accounts,
    WorldDirectory World,
    SessionTransportRegistry Transports)
{
    public GameConfigStore? Config { get; init; }

    public ILogger Logger { get; init; } = NullLogger.Instance;

    public ChatRequestPorts? Chat { get; init; }

    public ISocialService? Social { get; init; }

    public IPartyService? Party { get; init; }

    public IPartyPingService? PartyPings { get; init; }

    public IAuctionService? Auction { get; init; }

    public IMailService? Mail { get; init; }

    public IPasswordChangeService? Passwords { get; init; }

    public IConnectionRoleTracker? Roles { get; init; }

    public ICommandDispatcher? Commands { get; init; }

    public IOnlinePlayerRoster? Roster { get; init; }

    public ICommandAnswerPort? Answers { get; init; }

    /// <summary>Gets what sees every packet a handler is about to receive.</summary>
    public IPacketMiddleware<IPacket>? Probe { get; init; }

    /// <summary>Gets the observability paths when testing a dedicated server.</summary>
    public ObservabilityPaths? Observability { get; init; }

    public NetworkApplication Build()
    {
        WorldDoor door = WorldDoor.Public();
        return Startup.Build(
        new NetworkEndpoint(this.Listeners, CancellationToken.None, this.Probe is null ? [] : [this.Probe], this.Observability),
        new SignInParts(
            this.Accounts,
            this.Passwords ?? Substitute.For<IPasswordChangeService>(),
            this.Transports,
            this.Roles ?? NoRoles(),
            door,
            new GuestSeats(door)),
        this.World,
        new CommunityParts(
            this.Chat ?? new ChatRequestPorts(Substitute.For<IChatService>(), Substitute.For<IChatBlockRequests>(), Substitute.For<IOfferAnswers>()),
            this.Social ?? Substitute.For<ISocialService>(),
            this.Party ?? Substitute.For<IPartyService>(),
            this.PartyPings ?? Substitute.For<IPartyPingService>(),
            this.Auction ?? Substitute.For<IAuctionService>(),
            this.Mail ?? Substitute.For<IMailService>(),
            Substitute.For<IAchievementService>()),
        new CommandPorts(
            this.Commands ?? Substitute.For<ICommandDispatcher>(),
            this.Roster ?? Substitute.For<IOnlinePlayerRoster>(),
            this.Answers ?? Substitute.For<ICommandAnswerPort>()),
        this.Config ?? GameConfigStore.CreateEmpty(),
        this.Logger);
    }

    // Signs everyone in as a plain player and knows no caller, so no command tree is sent.
    private static IConnectionRoleTracker NoRoles()
    {
        ConnectionRoleTracker players = new(new RoleCommandAuthorization(RoleCatalog.CreateDefault()));
        IConnectionRoleTracker roles = Substitute.For<IConnectionRoleTracker>();
        _ = roles.RegisterSession(default, default, default!, default!)
            .ReturnsForAnyArgs(players.RegisterSession(1UL, System.Guid.NewGuid(), "player", string.Empty));
        return roles;
    }
}

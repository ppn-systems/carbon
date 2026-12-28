// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Configuration;
using Carbon.Abstractions.Identity;
using Carbon.Abstractions.Permissions;
using Carbon.Abstractions.Session;
using Carbon.Abstractions.World;
using Carbon.Contracts.Identity.SignIn;
using Carbon.Contracts.Identity.SignIn.S2C;
using Carbon.Handlers.Configuration;
using Carbon.Handlers.Session;
using Nalix.Abstractions.Networking;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Security;
using Nalix.Codec.Extensions;
using Nalix.Codec.Pooling;

namespace Carbon.Handlers.Identity;

/// <summary>What follows an answer to a sign-in: the session, the group of signed-in connections and the reply.</summary>
public sealed class SignInCompletion
{
    private readonly IWorldSessionGateway _world;
    private readonly IGameConfigStore _config;
    private readonly IConnectionRoleTracker? _roleTracker;
    private readonly IGuestSeats _seats;
    private readonly ISessionTransportRegistry _transports;
    private readonly Func<IConnectionGroupRegistry?> _groups;

    /// <summary>Initializes a new instance of the <see cref="SignInCompletion"/> class.</summary>
    /// <param name="world">The world a connection that signs in again leaves.</param>
    /// <param name="config">The config whose manifests a signed-in client is sent.</param>
    /// <param name="roleTracker">The permissions of a session (ADR-065); <see langword="null"/> where the host has none.</param>
    /// <param name="seats">The places of a local world's guests (ADR-203).</param>
    /// <param name="transports">Tells whether a line closed while its sign-in was answered.</param>
    /// <param name="groups">Returns the registry of connection groups, when there is one.</param>
    public SignInCompletion(
        IWorldSessionGateway world,
        IGameConfigStore config,
        IConnectionRoleTracker? roleTracker,
        IGuestSeats seats,
        ISessionTransportRegistry transports,
        Func<IConnectionGroupRegistry?> groups)
    {
        _world = world ?? throw new ArgumentNullException(nameof(world));
        _config = config ?? throw new ArgumentNullException(nameof(config));
        _roleTracker = roleTracker;
        _seats = seats ?? throw new ArgumentNullException(nameof(seats));
        _transports = transports ?? throw new ArgumentNullException(nameof(transports));
        _groups = groups ?? throw new ArgumentNullException(nameof(groups));
    }

    /// <summary>Answers a sign-in that is refused before anything is asked about it.</summary>
    public static ValueTask RefuseAsync(IPacketSender sender, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(sender);
        return SendSignInReplyAsync(sender, new AuthOutcome(AuthStatus.InvalidCredentials, Guid.Empty), ct);
    }

    /// <summary>Binds the connection to the account of a successful answer, then replies and sends the manifests.</summary>
    public async ValueTask CompleteAsync(
        IConnection connection,
        IPacketSender sender,
        ulong connectionId,
        AuthOutcome outcome,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(connection);
        ArgumentNullException.ThrowIfNull(sender);
        if (outcome.Status == AuthStatus.Ok)
        {
            if (connection.TryGetAccountId(out _))
            {
                _ = _world.LeaveWorld(connectionId);
                _seats.Leave(connectionId);
            }

            outcome = this.Seat(connection, connectionId, outcome);
        }

        if (outcome.Status == AuthStatus.Ok)
        {
            connection.SetAccountId(outcome.AccountId);
            if (_roleTracker is not null)
            {
                CompiledRole effectiveRole = _roleTracker.RegisterSession(
                    connectionId,
                    outcome.AccountId,
                    outcome.Username,
                    outcome.RoleId);
                connection.Level = effectiveRole.TransportLevel;
            }
            else
            {
                connection.Level = PermissionLevel.USER;
            }

            // The line may have closed while the password was hashed: its clean-up has then run and found nothing.
            if (_transports.IsStreamClosed(connectionId))
            {
                _seats.Leave(connectionId);
                _roleTracker?.ClearSession(connectionId);
                return;
            }

            if (_groups() is { } groups)
            {
                await groups.AddToGroupAsync(ConnectionGroupNames.Authenticated, connection, ct).ConfigureAwait(false);
            }
        }

        await SendSignInReplyAsync(sender, outcome, ct).ConfigureAwait(false);
        if (outcome.Status == AuthStatus.Ok)
        {
            await ConfigHandlers.SendManifestAsync(_config, sender, ct).ConfigureAwait(false);
            if (_config is Carbon.Abstractions.Modding.IServerModAssetStore assetStore)
            {
                await ConfigHandlers.SendAssetManifestAsync(assetStore, sender, ct).ConfigureAwait(false);
            }
        }
    }

    // Credentials that held still need a place in a local world: it may have been shut since they were given.
    private AuthOutcome Seat(IConnection connection, ulong connectionId, AuthOutcome outcome) =>
        _seats.TrySeat(connectionId, outcome.AccountId, outcome.Username, connection.NetworkEndpoint?.Address) switch
        {
            SeatOutcome.Seated => outcome,
            SeatOutcome.Full => new AuthOutcome(AuthStatus.WorldFull, Guid.Empty),
            SeatOutcome.SentOut => new AuthOutcome(AuthStatus.Locked, Guid.Empty),
            SeatOutcome.Closed or _ => new AuthOutcome(AuthStatus.InvalidCredentials, Guid.Empty),
        };

    private static ValueTask SendSignInReplyAsync(IPacketSender sender, AuthOutcome outcome, CancellationToken ct)
    {
        PacketScope<SignInReply> lease = PacketFactory<SignInReply>.Acquire();
        try
        {
            SignInReply reply = lease.Value;
            reply.Status = outcome.Status;
            reply.AccountId = outcome.AccountId;
            return sender.ReplyAsync(reply, ct).DisposeOnCompletionAsync(lease);
        }
        catch
        {
            lease.Dispose();
            throw;
        }
    }
}

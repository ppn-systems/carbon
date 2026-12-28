// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Commands;
using Carbon.Abstractions.Identity;
using Carbon.Abstractions.Permissions;
using Carbon.Abstractions.Session;
using Carbon.Abstractions.World;
using Carbon.Contracts.Common;
using Carbon.Contracts.Identity;
using Carbon.Contracts.Identity.SignIn.C2S;
using Carbon.Contracts.Identity.Tokens.C2S;
using Carbon.Handlers.Internal;
using Carbon.Handlers.Session;
using Nalix.Abstractions.Networking;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Primitives;
using Nalix.Abstractions.Security;

namespace Carbon.Handlers.Identity;

/// <summary>Packet handlers for coming and going: register, sign in by password or token, and log out.</summary>
[PacketHandler("Carbon.Identity.SignIn")]
public sealed class SignInHandlers
{
    private readonly IAccountSignIn _signIn;
    private readonly IAccountRegistration _registration;
    private readonly IWorldSessionGateway _world;
    private readonly ISessionTransportRegistry _transports;
    private readonly SignInCompletion _completion;
    private readonly IWorldDoor _door;
    private readonly IConnectionRoleTracker? _roleTracker;
    private readonly ICommandDispatcher? _commandDispatcher;
    private readonly IGuestSeats _seats;
    private readonly Func<IConnectionGroupRegistry?> _groups;

    /// <summary>Initializes a new instance of the <see cref="SignInHandlers"/> class.</summary>
    /// <param name="signIn">Signs accounts in.</param>
    /// <param name="registration">Registers accounts.</param>
    /// <param name="world">The world a logout leaves.</param>
    /// <param name="transports">Session transport registry.</param>
    /// <param name="completion">What follows an answer.</param>
    /// <param name="door">Which addresses may sign in.</param>
    /// <param name="seats">The places of a local world's guests, given up at logout.</param>
    /// <param name="roleTracker">The permissions of a session, cleared at logout; <see langword="null"/> where the host has none.</param>
    /// <param name="commandDispatcher">The command state of a connection, cleared at logout; <see langword="null"/> where the host has none.</param>
    /// <param name="groups">Returns the registry of connection groups, when there is one.</param>
    public SignInHandlers(
        IAccountSignIn signIn,
        IAccountRegistration registration,
        IWorldSessionGateway world,
        ISessionTransportRegistry transports,
        SignInCompletion completion,
        IWorldDoor door,
        IGuestSeats seats,
        IConnectionRoleTracker? roleTracker,
        ICommandDispatcher? commandDispatcher,
        Func<IConnectionGroupRegistry?> groups)
    {
        _signIn = signIn ?? throw new ArgumentNullException(nameof(signIn));
        _registration = registration ?? throw new ArgumentNullException(nameof(registration));
        _world = world ?? throw new ArgumentNullException(nameof(world));
        _transports = transports ?? throw new ArgumentNullException(nameof(transports));
        _completion = completion ?? throw new ArgumentNullException(nameof(completion));
        _door = door ?? throw new ArgumentNullException(nameof(door));
        _seats = seats ?? throw new ArgumentNullException(nameof(seats));
        _roleTracker = roleTracker;
        _commandDispatcher = commandDispatcher;
        _groups = groups ?? throw new ArgumentNullException(nameof(groups));
    }

    /// <summary>Opcode <c>0x2000</c>. Registers a new account and elevates the session upon success.</summary>
    [PacketOpcode(IdentityOpCode.RegisterAccount)]
    [PacketPermission(PermissionLevel.NONE)]
    [PacketEncryption(true)]
    [PacketRateLimit(5, 5)]
    [PacketTimeout(10_000)]
    public async ValueTask HandleRegisterAccountAsync(IPacketContext<RegisterAccount> context)
    {
        ArgumentNullException.ThrowIfNull(context);

        RegisterAccount req = context.Packet;

        // Captured before the first await: the pooled context may be recycled while the hash runs (audit TS-4).
        IConnection connection = context.Connection;
        IPacketSender sender = context.Sender;
        CancellationToken ct = context.CancellationToken;
        if (!_door.Admits(connection.NetworkEndpoint?.Address))
        {
            await SignInCompletion.RefuseAsync(sender, ct).ConfigureAwait(false);
            return;
        }

        ulong connectionId = _transports.ResolveLogicalConnectionId(connection);
        AuthOutcome outcome = await _registration
            .RegisterAsync(req.Username, req.Password, req.ClientProtocolVersion, connection.NetworkEndpoint?.Address, ct)
            .ConfigureAwait(false);

        await _completion.CompleteAsync(connection, sender, connectionId, outcome, ct).ConfigureAwait(false);
    }

    /// <summary>Opcode <c>0x2002</c>. Authenticates an existing account and elevates the session upon success.</summary>
    [PacketOpcode(IdentityOpCode.SignIn)]
    [PacketPermission(PermissionLevel.NONE)]
    [PacketEncryption(true)]
    [PacketRateLimit(5, 5)]
    [PacketTimeout(10_000)]
    public async ValueTask HandleSignInAsync(IPacketContext<SignIn> context)
    {
        ArgumentNullException.ThrowIfNull(context);

        SignIn req = context.Packet;

        // Captured before the first await: the pooled context may be recycled while the hash runs (audit TS-4).
        IConnection connection = context.Connection;
        IPacketSender sender = context.Sender;
        CancellationToken ct = context.CancellationToken;
        if (!_door.Admits(connection.NetworkEndpoint?.Address))
        {
            await SignInCompletion.RefuseAsync(sender, ct).ConfigureAwait(false);
            return;
        }

        ulong connectionId = _transports.ResolveLogicalConnectionId(connection);
        AuthOutcome outcome = await _signIn
            .LoginAsync(req.Username, req.Password, req.ClientProtocolVersion, connection.NetworkEndpoint?.Address, ct)
            .ConfigureAwait(false);

        await _completion.CompleteAsync(connection, sender, connectionId, outcome, ct).ConfigureAwait(false);
    }

    /// <summary>Opcode <c>0x2004</c>. Logs out, removes world session, and clears connection identity.</summary>
    [PacketOpcode(IdentityOpCode.SignOut)]
    [PacketPermission(PermissionLevel.USER)]
    public async ValueTask HandleSignOutAsync(IPacketContext<SignOut> context)
    {
        ArgumentNullException.ThrowIfNull(context);

        // Captured before the first await: the pooled context may be recycled once we suspend (audit TS-4).
        IConnection connection = context.Connection;
        IPacketSender sender = context.Sender;
        CancellationToken ct = context.CancellationToken;
        ulong connectionId = _transports.ResolveLogicalConnectionId(connection);
        _transports.DisconnectPairedDatagram(connectionId);
        _ = _world.LeaveWorld(connectionId);
        _seats.Leave(connectionId);
        _roleTracker?.ClearSession(connectionId);
        _commandDispatcher?.ClearConnection(connectionId);
        connection.ClearAccountId();
        connection.Level = PermissionLevel.NONE;

        if (_groups() is { } groups)
        {
            await groups.RemoveFromGroupAsync(ConnectionGroupNames.Authenticated, connection, ct).ConfigureAwait(false);
        }

        await PacketReplies.SendMutationAsync(sender, OpStatus.Ok, IdentityOpCode.SignOut, ct).ConfigureAwait(false);
    }

    /// <summary>Opcode <c>0x2022</c>. Signs in with a remember-me token and elevates the session upon success.</summary>
    [PacketOpcode(IdentityOpCode.SignInWithToken)]
    [PacketPermission(PermissionLevel.NONE)]
    [PacketEncryption(true)]
    [PacketRateLimit(5, 5)]
    [PacketTimeout(10_000)]
    public async ValueTask HandleSignInWithTokenAsync(IPacketContext<SignInWithToken> context)
    {
        ArgumentNullException.ThrowIfNull(context);

        SignInWithToken req = context.Packet;
        Bytes32 token = req.Token;
        ushort protocolVersion = req.ClientProtocolVersion;

        // Captured before the first await: the pooled context may be recycled while the store runs (audit TS-4).
        IConnection connection = context.Connection;
        IPacketSender sender = context.Sender;
        CancellationToken ct = context.CancellationToken;

        if (!_door.Admits(connection.NetworkEndpoint?.Address))
        {
            await SignInCompletion.RefuseAsync(sender, ct).ConfigureAwait(false);
            return;
        }

        ulong connectionId = _transports.ResolveLogicalConnectionId(connection);
        AuthOutcome outcome = await _signIn
            .LoginWithRememberTokenAsync(token, protocolVersion, ct)
            .ConfigureAwait(false);
        Bytes32.Wipe(ref token);

        await _completion.CompleteAsync(connection, sender, connectionId, outcome, ct).ConfigureAwait(false);
    }
}

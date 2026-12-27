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
    private readonly LoopbackRule _loopback;
    private readonly IConnectionRoleTracker? _roleTracker;
    private readonly ICommandDispatcher? _commandDispatcher;
    private readonly Func<IConnectionGroupRegistry?> _groups;

    /// <summary>Initializes a new instance of the <see cref="SignInHandlers"/> class.</summary>
    /// <param name="signIn">Signs accounts in.</param>
    /// <param name="registration">Registers accounts.</param>
    /// <param name="world">The world a logout leaves.</param>
    /// <param name="transports">Session transport registry.</param>
    /// <param name="completion">What follows an answer.</param>
    /// <param name="loopback">Which addresses may sign in.</param>
    /// <param name="roleTracker">The permissions of a session, cleared at logout; <see langword="null"/> where the host has none.</param>
    /// <param name="commandDispatcher">The command state of a connection, cleared at logout; <see langword="null"/> where the host has none.</param>
    /// <param name="groups">Returns the registry of connection groups, when there is one.</param>
    public SignInHandlers(
        IAccountSignIn signIn,
        IAccountRegistration registration,
        IWorldSessionGateway world,
        ISessionTransportRegistry transports,
        SignInCompletion completion,
        LoopbackRule loopback,
        IConnectionRoleTracker? roleTracker,
        ICommandDispatcher? commandDispatcher,
        Func<IConnectionGroupRegistry?> groups)
    {
        _signIn = signIn ?? throw new ArgumentNullException(nameof(signIn));
        _registration = registration ?? throw new ArgumentNullException(nameof(registration));
        _world = world ?? throw new ArgumentNullException(nameof(world));
        _transports = transports ?? throw new ArgumentNullException(nameof(transports));
        _completion = completion ?? throw new ArgumentNullException(nameof(completion));
        _loopback = loopback ?? throw new ArgumentNullException(nameof(loopback));
        _roleTracker = roleTracker;
        _commandDispatcher = commandDispatcher;
        _groups = groups ?? throw new ArgumentNullException(nameof(groups));
    }

    /// <summary>Opcode <c>0x0101</c>. Registers a new account and elevates the session upon success.</summary>
    [PacketOpcode(IdentityOpCode.Register)]
    [PacketPermission(PermissionLevel.NONE)]
    [PacketEncryption(true)]
    [PacketRateLimit(5, 5)]
    [PacketTimeout(10_000)]
    public async ValueTask HandleRegisterAsync(IPacketContext<AuthRegister> context)
    {
        ArgumentNullException.ThrowIfNull(context);

        AuthRegister req = context.Packet;

        // Captured before the first await: the pooled context may be recycled while the hash runs (audit TS-4).
        IConnection connection = context.Connection;
        IPacketSender sender = context.Sender;
        CancellationToken ct = context.CancellationToken;
        if (_loopback.Refuses(connection.NetworkEndpoint?.Address))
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

    /// <summary>Opcode <c>0x0102</c>. Authenticates an existing account and elevates the session upon success.</summary>
    [PacketOpcode(IdentityOpCode.Login)]
    [PacketPermission(PermissionLevel.NONE)]
    [PacketEncryption(true)]
    [PacketRateLimit(5, 5)]
    [PacketTimeout(10_000)]
    public async ValueTask HandleLoginAsync(IPacketContext<AuthLogin> context)
    {
        ArgumentNullException.ThrowIfNull(context);

        AuthLogin req = context.Packet;

        // Captured before the first await: the pooled context may be recycled while the hash runs (audit TS-4).
        IConnection connection = context.Connection;
        IPacketSender sender = context.Sender;
        CancellationToken ct = context.CancellationToken;
        if (_loopback.Refuses(connection.NetworkEndpoint?.Address))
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

    /// <summary>Opcode <c>0x0106</c>. Logs out, removes world session, and clears connection identity.</summary>
    [PacketOpcode(IdentityOpCode.Logout)]
    [PacketPermission(PermissionLevel.USER)]
    public async ValueTask HandleLogoutAsync(IPacketContext<AuthLogout> context)
    {
        ArgumentNullException.ThrowIfNull(context);

        // Captured before the first await: the pooled context may be recycled once we suspend (audit TS-4).
        IConnection connection = context.Connection;
        IPacketSender sender = context.Sender;
        CancellationToken ct = context.CancellationToken;
        ulong connectionId = _transports.ResolveLogicalConnectionId(connection);
        _transports.DisconnectPairedDatagram(connectionId);
        _ = _world.LeaveWorld(connectionId);
        _roleTracker?.ClearSession(connectionId);
        _commandDispatcher?.ClearConnection(connectionId);
        connection.ClearAccountId();
        connection.Level = PermissionLevel.NONE;

        if (_groups() is { } groups)
        {
            await groups.RemoveFromGroupAsync(ConnectionGroupNames.Authenticated, connection, ct).ConfigureAwait(false);
        }

        await PacketReplies.SendMutationAsync(sender, OpStatus.Ok, IdentityOpCode.Logout, ct).ConfigureAwait(false);
    }

    /// <summary>Opcode <c>0x0108</c>. Signs in with a remember-me token and elevates the session upon success.</summary>
    [PacketOpcode(IdentityOpCode.TokenSignInRequest)]
    [PacketPermission(PermissionLevel.NONE)]
    [PacketEncryption(true)]
    [PacketRateLimit(5, 5)]
    [PacketTimeout(10_000)]
    public async ValueTask HandleTokenSignInAsync(IPacketContext<TokenSignInRequest> context)
    {
        ArgumentNullException.ThrowIfNull(context);

        TokenSignInRequest req = context.Packet;
        Bytes32 token = req.Token;
        ushort protocolVersion = req.ClientProtocolVersion;

        // Captured before the first await: the pooled context may be recycled while the store runs (audit TS-4).
        IConnection connection = context.Connection;
        IPacketSender sender = context.Sender;
        CancellationToken ct = context.CancellationToken;

        if (_loopback.Refuses(connection.NetworkEndpoint?.Address))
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

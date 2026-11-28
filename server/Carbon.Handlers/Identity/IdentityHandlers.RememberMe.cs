// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Identity;
using Carbon.Contracts.Common;
using Carbon.Contracts.Identity;
using Carbon.Contracts.Items;
using Carbon.Contracts.Items.C2S;
using Carbon.Contracts.Items.S2C;
using Carbon.Handlers.Config;
using Carbon.Handlers.Internal;
using Carbon.Handlers.Session;
using Nalix.Abstractions.Networking;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Primitives;
using Nalix.Abstractions.Security;
using Nalix.Codec.Extensions;
using Nalix.Codec.Pooling;

namespace Carbon.Handlers.Identity;

/// <summary>Remember-me sign-in handlers (ADR-037): issue, sign in with, and revoke a token.</summary>
public sealed partial class IdentityHandlers
{
    /// <summary>Opcode <c>0x40A0</c>. Issues a remember-me token for the signed-in account.</summary>
    [PacketOpcode(ItemOpCode.RememberTokenRequest)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketEncryption(true)]
    [PacketRateLimit(5, 5)]
    [PacketTimeout(5_000)]
    public async ValueTask HandleRememberTokenRequestAsync(IPacketContext<RememberTokenRequest> context)
    {
        ArgumentNullException.ThrowIfNull(context);

        // Captured before the first await: the pooled context may be recycled while the store runs (audit TS-4).
        IPacketSender sender = context.Sender;
        CancellationToken ct = context.CancellationToken;
        if (!context.Connection.TryGetAccountId(out Guid accountId))
        {
            await SendRememberTokenAsync(sender, OpStatus.Forbidden, Bytes32.Zero, 0L).ConfigureAwait(false);
            return;
        }

        RememberTokenIssue issued = await _authService.IssueRememberTokenAsync(accountId, ct).ConfigureAwait(false);
        await SendRememberTokenAsync(sender, OpStatus.Ok, issued.Token, issued.ExpiresAtUtc.ToUnixTimeSeconds()).ConfigureAwait(false);
    }

    /// <summary>Opcode <c>0x40A2</c>. Signs in with a remember-me token and elevates the session upon success.</summary>
    [PacketOpcode(ItemOpCode.TokenSignInRequest)]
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
        ulong connectionId = _transports.ResolveLogicalConnectionId(connection);
        AuthOutcome outcome = await _authService
            .LoginWithRememberTokenAsync(token, protocolVersion, ct)
            .ConfigureAwait(false);
        Bytes32.Wipe(ref token);

        if (outcome.Status == AuthStatus.Ok)
        {
            if (connection.TryGetAccountId(out _))
            {
                _ = _world.LeaveWorld(connectionId);
            }

            connection.SetAccountId(outcome.AccountId);
            connection.Level = PermissionLevel.USER;
            await this.AddAuthenticatedGroupMemberAsync(connection, ct).ConfigureAwait(false);
        }

        await SendAuthResultAsync(sender, outcome).ConfigureAwait(false);
        if (outcome.Status == AuthStatus.Ok)
        {
            await ConfigHandlers.SendManifestAsync(_config, sender, ct).ConfigureAwait(false);
        }
    }

    /// <summary>Opcode <c>0x40A3</c>. Revokes a remember-me token; holding the token is the authority.</summary>
    [PacketOpcode(ItemOpCode.RememberTokenRevoke)]
    [PacketPermission(PermissionLevel.NONE)]
    [PacketEncryption(true)]
    [PacketRateLimit(5, 5)]
    [PacketTimeout(5_000)]
    public async ValueTask HandleRememberTokenRevokeAsync(IPacketContext<RememberTokenRevoke> context)
    {
        ArgumentNullException.ThrowIfNull(context);

        Bytes32 token = context.Packet.Token;
        IPacketSender sender = context.Sender;
        CancellationToken ct = context.CancellationToken;
        await _authService.RevokeRememberTokenAsync(token, ct).ConfigureAwait(false);
        Bytes32.Wipe(ref token);
        await PacketReplies.SendMutationAsync(sender, OpStatus.Ok, ItemOpCode.RememberTokenRevoke).ConfigureAwait(false);
    }

    private static ValueTask SendRememberTokenAsync(IPacketSender sender, OpStatus status, Bytes32 token, long expiresAtUnixSeconds)
    {
        PacketScope<RememberTokenResult> lease = PacketFactory<RememberTokenResult>.Acquire();
        try
        {
            RememberTokenResult reply = lease.Value;
            reply.Status = status;
            reply.Token = token;
            reply.ExpiresAtUnixSeconds = expiresAtUnixSeconds;
            return sender.ReplyAsync(reply).DisposeOnCompletionAsync(lease);
        }
        catch
        {
            lease.Dispose();
            throw;
        }
    }
}

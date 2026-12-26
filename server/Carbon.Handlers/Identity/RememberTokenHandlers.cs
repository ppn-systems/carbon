// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Identity;
using Carbon.Contracts.Common;
using Carbon.Contracts.Identity;
using Carbon.Contracts.Identity.C2S;
using Carbon.Contracts.Identity.S2C;
using Carbon.Handlers.Internal;
using Carbon.Handlers.Session;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Primitives;
using Nalix.Abstractions.Security;
using Nalix.Codec.Extensions;
using Nalix.Codec.Pooling;

namespace Carbon.Handlers.Identity;

/// <summary>Packet handlers for remember-me tokens (ADR-037): issue one and revoke one.</summary>
[PacketHandler("Carbon.Identity.RememberTokens")]
public sealed class RememberTokenHandlers
{
    private readonly IAccountSignIn _signIn;
    private readonly LoopbackRule _loopback;

    /// <summary>Initializes a new instance of the <see cref="RememberTokenHandlers"/> class.</summary>
    /// <param name="signIn">Issues and revokes the tokens it signs in with.</param>
    /// <param name="loopback">A singleplayer world issues no token.</param>
    public RememberTokenHandlers(IAccountSignIn signIn, LoopbackRule loopback)
    {
        _signIn = signIn ?? throw new ArgumentNullException(nameof(signIn));
        _loopback = loopback ?? throw new ArgumentNullException(nameof(loopback));
    }

    /// <summary>Opcode <c>0x0107</c>. Issues a remember-me token for the signed-in account.</summary>
    [PacketOpcode(IdentityOpCode.RememberTokenRequest)]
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
        if (_loopback.IsLoopbackOnly || !context.Connection.TryGetAccountId(out Guid accountId))
        {
            await SendRememberTokenAsync(sender, OpStatus.Forbidden, Bytes32.Zero, 0L, ct).ConfigureAwait(false);
            return;
        }

        RememberTokenIssue issued = await _signIn.IssueRememberTokenAsync(accountId, ct).ConfigureAwait(false);
        if (issued.Token.IsZero)
        {
            await SendRememberTokenAsync(sender, OpStatus.Forbidden, Bytes32.Zero, 0L, ct).ConfigureAwait(false);
            return;
        }

        await SendRememberTokenAsync(sender, OpStatus.Ok, issued.Token, issued.ExpiresAtUtc.ToUnixTimeSeconds(), ct).ConfigureAwait(false);
    }

    /// <summary>Opcode <c>0x0109</c>. Revokes a remember-me token; holding the token is the authority.</summary>
    [PacketOpcode(IdentityOpCode.RememberTokenRevoke)]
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
        await _signIn.RevokeRememberTokenAsync(token, ct).ConfigureAwait(false);
        Bytes32.Wipe(ref token);
        await PacketReplies.SendMutationAsync(sender, OpStatus.Ok, IdentityOpCode.RememberTokenRevoke, ct).ConfigureAwait(false);
    }

    private static ValueTask SendRememberTokenAsync(
        IPacketSender sender,
        OpStatus status,
        Bytes32 token,
        long expiresAtUnixSeconds,
        CancellationToken ct)
    {
        PacketScope<RememberTokenResult> lease = PacketFactory<RememberTokenResult>.Acquire();
        try
        {
            RememberTokenResult reply = lease.Value;
            reply.Status = status;
            reply.Token = token;
            reply.ExpiresAtUnixSeconds = expiresAtUnixSeconds;
            return sender.ReplyAsync(reply, ct).DisposeOnCompletionAsync(lease);
        }
        catch
        {
            lease.Dispose();
            throw;
        }
    }
}

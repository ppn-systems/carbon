// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Identity;
using Carbon.Contracts.Common;
using Carbon.Contracts.Identity;
using Carbon.Contracts.Identity.Tokens.C2S;
using Carbon.Contracts.Identity.Tokens.S2C;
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
    private readonly IRememberTokens _tokens;
    private readonly LoopbackRule _loopback;

    /// <summary>Initializes a new instance of the <see cref="RememberTokenHandlers"/> class.</summary>
    /// <param name="tokens">Issues and revokes the tokens.</param>
    /// <param name="loopback">A singleplayer world issues no token.</param>
    public RememberTokenHandlers(IRememberTokens tokens, LoopbackRule loopback)
    {
        _tokens = tokens ?? throw new ArgumentNullException(nameof(tokens));
        _loopback = loopback ?? throw new ArgumentNullException(nameof(loopback));
    }

    /// <summary>Opcode <c>0x2020</c>. Issues a remember-me token for the signed-in account.</summary>
    [PacketOpcode(IdentityOpCode.IssueRememberToken)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketEncryption(true)]
    [PacketRateLimit(5, 5)]
    [PacketTimeout(5_000)]
    public async ValueTask HandleIssueRememberTokenAsync(IPacketContext<IssueRememberToken> context)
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

        RememberTokenIssue issued = await _tokens.IssueAsync(accountId, ct).ConfigureAwait(false);
        if (issued.Token.IsZero)
        {
            await SendRememberTokenAsync(sender, OpStatus.Forbidden, Bytes32.Zero, 0L, ct).ConfigureAwait(false);
            return;
        }

        await SendRememberTokenAsync(sender, OpStatus.Ok, issued.Token, issued.ExpiresAtUtc.ToUnixTimeSeconds(), ct).ConfigureAwait(false);
    }

    /// <summary>Opcode <c>0x2024</c>. Revokes a remember-me token; holding the token is the authority.</summary>
    [PacketOpcode(IdentityOpCode.RevokeRememberToken)]
    [PacketPermission(PermissionLevel.NONE)]
    [PacketEncryption(true)]
    [PacketRateLimit(5, 5)]
    [PacketTimeout(5_000)]
    public async ValueTask HandleRevokeRememberTokenAsync(IPacketContext<RevokeRememberToken> context)
    {
        ArgumentNullException.ThrowIfNull(context);

        Bytes32 token = context.Packet.Token;
        IPacketSender sender = context.Sender;
        CancellationToken ct = context.CancellationToken;
        await _tokens.RevokeAsync(token, ct).ConfigureAwait(false);
        Bytes32.Wipe(ref token);
        await PacketReplies.SendMutationAsync(sender, OpStatus.Ok, IdentityOpCode.RevokeRememberToken, ct).ConfigureAwait(false);
    }

    private static ValueTask SendRememberTokenAsync(
        IPacketSender sender,
        OpStatus status,
        Bytes32 token,
        long expiresAtUnixSeconds,
        CancellationToken ct)
    {
        PacketScope<IssueRememberTokenReply> lease = PacketFactory<IssueRememberTokenReply>.Acquire();
        try
        {
            IssueRememberTokenReply reply = lease.Value;
            reply.Status = status;
            reply.Token = token;
            reply.ExpiresAtUnixMs = expiresAtUnixSeconds * 1000L;
            return sender.ReplyAsync(reply, ct).DisposeOnCompletionAsync(lease);
        }
        catch
        {
            lease.Dispose();
            throw;
        }
    }
}

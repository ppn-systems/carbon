// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Contracts.Identity;
using Carbon.Contracts.Identity.C2S;
using Carbon.Contracts.Identity.S2C;
using Carbon.Handlers.Session;
using Nalix.Abstractions.Networking;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Security;
using Nalix.Codec.Extensions;
using Nalix.Codec.Pooling;

namespace Carbon.Handlers.Identity;

/// <summary>Password change and sign-out of the other devices (ADR-127).</summary>
public sealed partial class IdentityHandlers
{
    /// <summary>Opcode <c>0x010B</c>. Changes the password, or only signs every other device out.</summary>
    [PacketOpcode(IdentityOpCode.PasswordChange)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketEncryption(true)]
    [PacketRateLimit(5, 5)]
    [PacketTimeout(10_000)]
    public async ValueTask HandlePasswordChangeAsync(IPacketContext<PasswordChangeRequest> context)
    {
        ArgumentNullException.ThrowIfNull(context);

        // Captured before the first await: the pooled context may be recycled while the hash runs (audit TS-4).
        PasswordChangeRequest request = context.Packet;
        string currentPassword = request.CurrentPassword;
        string newPassword = request.NewPassword;
        IConnection connection = context.Connection;
        IPacketSender sender = context.Sender;
        CancellationToken ct = context.CancellationToken;
        ulong connectionId = _transports.ResolveLogicalConnectionId(connection);
        if (!connection.TryGetAccountId(out Guid accountId))
        {
            await SendPasswordChangeResultAsync(sender, PasswordChangeCode.WrongPassword, ct).ConfigureAwait(false);
            return;
        }

        PasswordChangeCode code = await _authService
            .ChangePasswordAsync(accountId, currentPassword, newPassword, connection.NetworkEndpoint?.Address, ct)
            .ConfigureAwait(false);
        if (code == PasswordChangeCode.Ok)
        {
            await this.CloseOtherSessionsAsync(accountId, connectionId).ConfigureAwait(false);
        }

        await SendPasswordChangeResultAsync(sender, code, ct).ConfigureAwait(false);
    }

    // No cancellation: the password is already changed.
    private async ValueTask CloseOtherSessionsAsync(Guid accountId, ulong keptConnectionId)
    {
        if (_roleTracker is null || _disconnect is null)
        {
            return;
        }

        List<ulong> connections = [];
        _roleTracker.CollectConnectionsForAccount(accountId, connections);
        for (int i = 0; i < connections.Count; i++)
        {
            if (connections[i] != keptConnectionId)
            {
                _disconnect.DisconnectSession(connections[i], "signed_out_elsewhere");
            }
        }

        // A session being closed may have asked for a remember-me token meanwhile.
        await _authService.RevokeRememberTokensAsync(accountId, CancellationToken.None).ConfigureAwait(false);
    }

    private static ValueTask SendPasswordChangeResultAsync(IPacketSender sender, PasswordChangeCode code, CancellationToken ct)
    {
        PacketScope<PasswordChangeResult> lease = PacketFactory<PasswordChangeResult>.Acquire();
        try
        {
            PasswordChangeResult reply = lease.Value;
            reply.Code = code;
            return sender.ReplyAsync(reply, ct).DisposeOnCompletionAsync(lease);
        }
        catch
        {
            lease.Dispose();
            throw;
        }
    }
}

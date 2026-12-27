// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Identity;
using Carbon.Abstractions.Session;
using Carbon.Contracts.Identity;
using Carbon.Contracts.Identity.Passwords;
using Carbon.Contracts.Identity.Passwords.C2S;
using Carbon.Contracts.Identity.Passwords.S2C;
using Carbon.Handlers.Session;
using Nalix.Abstractions.Networking;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Security;
using Nalix.Codec.Extensions;
using Nalix.Codec.Pooling;

namespace Carbon.Handlers.Identity;

/// <summary>Packet handlers for password change and sign-out of the other devices (ADR-127).</summary>
[PacketHandler("Carbon.Identity.Passwords")]
public sealed class PasswordHandlers
{
    private readonly ISessionTransportRegistry _transports;
    private readonly IPasswordChangeService? _passwords;

    /// <summary>Initializes a new instance of the <see cref="PasswordHandlers"/> class.</summary>
    /// <param name="transports">Session transport registry.</param>
    /// <param name="passwords">Changes passwords; where the host has none, a change answers Unavailable.</param>
    public PasswordHandlers(ISessionTransportRegistry transports, IPasswordChangeService? passwords)
    {
        _transports = transports ?? throw new ArgumentNullException(nameof(transports));
        _passwords = passwords;
    }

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

        PasswordChangeCode code = _passwords is null
            ? PasswordChangeCode.Unavailable
            : await _passwords
                .ChangeAsync(accountId, connectionId, currentPassword, newPassword, connection.NetworkEndpoint?.Address, ct)
                .ConfigureAwait(false);
        await SendPasswordChangeResultAsync(sender, code, ct).ConfigureAwait(false);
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

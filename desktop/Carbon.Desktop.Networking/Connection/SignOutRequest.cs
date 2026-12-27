// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Contracts.Common;
using Carbon.Contracts.Identity.SignIn.C2S;
using Carbon.Desktop.Networking.Session;
using Nalix.Codec.Pooling;
using Nalix.SDK.Options;
using Nalix.SDK.Transport;
using Nalix.SDK.Transport.Extensions;

namespace Carbon.Desktop.Networking.Connection;

/// <summary>Tells the server that the account signs out. Runs on the pool.</summary>
internal static class SignOutRequest
{
    /// <summary>Sends it and waits briefly for the answer; the client signs out whatever the server says.</summary>
    public static async Task SendAsync(TcpSession tcp, CancellationToken ct)
    {
        try
        {
            RequestOptions reqOpts = RequestOptions.Default.WithTimeout(2000).WithEncrypt(tcp.State.EncryptionEnabled).WithFailOnDirective(true);
            using PacketScope<AuthLogout> lease = PacketFactory<AuthLogout>.Acquire();
            using MutationResult _ = await tcp.RequestAsync<MutationResult>(lease.Value, reqOpts, MutationReplies.Logout, ct).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            // Best-effort server logout before the local world is cleared.
        }
    }
}

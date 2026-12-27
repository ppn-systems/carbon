// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Threading;
using System.Threading.Tasks;
using Carbon.Contracts.Common.Wire;
using Carbon.Contracts.Identity.SignIn.C2S;
using Carbon.Contracts.Identity.SignIn.S2C;
using Carbon.Contracts.Identity.Tokens.C2S;
using Nalix.Abstractions.Primitives;
using Nalix.Codec.Pooling;
using Nalix.SDK.Options;
using Nalix.SDK.Transport;
using Nalix.SDK.Transport.Extensions;

namespace Carbon.Desktop.Networking.Connection;

/// <summary>
/// The two requests that sign in on an open link. The pooled request keeps no secret: its password or token is wiped
/// before it goes back, also after a failure. Any thread calls them.
/// </summary>
internal static class SignInRequests
{
    /// <summary>Signs in with a user name and a password.</summary>
    public static async Task<SignInResultEvent> WithPasswordAsync(TcpSession tcp, RequestOptions reqOpts, string username, string password, CancellationToken ct)
    {
        using PacketScope<SignIn> lease = PacketFactory<SignIn>.Acquire();
        lease.Value.Username = username;
        lease.Value.Password = password;
        lease.Value.ClientProtocolVersion = WireProtocol.Version;
        try
        {
            return await tcp.RequestAsync<SignInResultEvent>(lease.Value, reqOpts, predicate: null, ct).ConfigureAwait(false);
        }
        finally
        {
            lease.Value.Password = string.Empty; // the pooled request must not keep the secret
        }
    }

    /// <summary>Signs in with a remember-me token.</summary>
    public static async Task<SignInResultEvent> WithTokenAsync(TcpSession tcp, RequestOptions reqOpts, Bytes32 token, CancellationToken ct)
    {
        using PacketScope<SignInWithToken> lease = PacketFactory<SignInWithToken>.Acquire();
        lease.Value.Token = token;
        lease.Value.ClientProtocolVersion = WireProtocol.Version;
        try
        {
            return await tcp.RequestAsync<SignInResultEvent>(lease.Value, reqOpts, predicate: null, ct).ConfigureAwait(false);
        }
        finally
        {
            lease.Value.Token = Bytes32.Zero; // the pooled request must not keep the secret
        }
    }
}

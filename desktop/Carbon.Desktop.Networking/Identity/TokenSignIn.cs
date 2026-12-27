// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Threading;
using System.Threading.Tasks;
using Carbon.Contracts.Identity.SignIn.S2C;
using Carbon.Desktop.Abstractions.Identity;
using Carbon.Desktop.Networking.Connection;
using Nalix.Abstractions.Primitives;
using Nalix.SDK.Options;
using Nalix.SDK.Transport;

namespace Carbon.Desktop.Networking.Identity;

/// <summary>Signs in with a remember-me token.</summary>
/// <param name="token">The token kept from an earlier sign-in.</param>
internal sealed class TokenSignIn(Bytes32 token) : SignInWay
{
    public override AuthenticationStatus? Refusal => token.IsZero ? AuthenticationStatus.InvalidCredentials : null;

    public override AuthenticationStatus Accepted => AuthenticationStatus.SignedIn;

    public override Task<SignInResultEvent> AskAsync(TcpSession tcp, RequestOptions reqOpts, CancellationToken ct) =>
        SignInRequests.WithTokenAsync(tcp, reqOpts, token, ct);

    public override void Keep(RememberedSignIn signIn, string host, ushort port) => signIn.KeepToken(host, port, token);
}

// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Threading;
using System.Threading.Tasks;
using Carbon.Contracts.Identity.SignIn.S2C;
using Carbon.Desktop.Abstractions.Identity;
using Carbon.Desktop.Networking.Connection;
using Nalix.SDK.Options;
using Nalix.SDK.Transport;

namespace Carbon.Desktop.Networking.Identity;

/// <summary>Signs in to an account with its user name and password.</summary>
/// <param name="username">The user name as typed; it is trimmed before it is used.</param>
/// <param name="password">The password as typed.</param>
internal sealed class PasswordSignIn(string username, string password) : SignInWay
{
    private readonly string _username = username?.Trim() ?? string.Empty;

    public override AuthenticationStatus? Refusal =>
        _username.Length == 0 || string.IsNullOrEmpty(password) ? AuthenticationStatus.CredentialsRequired : null;

    public override AuthenticationStatus Accepted => AuthenticationStatus.SignedIn;

    public override Task<SignInResultEvent> AskAsync(TcpSession tcp, RequestOptions reqOpts, CancellationToken ct) =>
        SignInRequests.WithPasswordAsync(tcp, reqOpts, _username, password, ct);

    public override void Keep(RememberedSignIn signIn, string host, ushort port) => signIn.KeepPassword(host, port, _username, password);
}

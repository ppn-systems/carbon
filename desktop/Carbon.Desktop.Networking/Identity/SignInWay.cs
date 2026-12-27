// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Threading;
using System.Threading.Tasks;
using Carbon.Contracts.Identity.SignIn.S2C;
using Carbon.Desktop.Abstractions.Identity;
using Carbon.Desktop.Networking.Connection;
using Nalix.SDK.Options;
using Nalix.SDK.Transport;

namespace Carbon.Desktop.Networking.Identity;

/// <summary>One way to sign in: what it needs, what it asks the server and what a reconnect repeats afterwards.</summary>
internal abstract class SignInWay
{
    /// <summary>Gets why what the player gave cannot be sent, or <see langword="null"/> when it can.</summary>
    public abstract AuthenticationStatus? Refusal { get; }

    /// <summary>Gets what an accepted request comes to.</summary>
    public abstract AuthenticationStatus Accepted { get; }

    /// <summary>Sends the request over an open link and waits for the answer.</summary>
    public abstract Task<SignInResultEvent> AskAsync(TcpSession tcp, RequestOptions reqOpts, CancellationToken ct);

    /// <summary>Keeps what signs in again after the link is lost.</summary>
    public abstract void Keep(RememberedSignIn signIn, string host, ushort port);
}

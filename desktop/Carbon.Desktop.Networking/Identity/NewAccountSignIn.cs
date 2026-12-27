// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Threading;
using System.Threading.Tasks;
using Carbon.Contracts.Common.Wire;
using Carbon.Contracts.Identity.Characters;
using Carbon.Contracts.Identity.Passwords;
using Carbon.Contracts.Identity.SignIn.C2S;
using Carbon.Contracts.Identity.SignIn.S2C;
using Carbon.Desktop.Abstractions.Identity;
using Carbon.Desktop.Networking.Connection;
using Nalix.Codec.Pooling;
using Nalix.SDK.Options;
using Nalix.SDK.Transport;
using Nalix.SDK.Transport.Extensions;

namespace Carbon.Desktop.Networking.Identity;

/// <summary>Makes an account, which signs in to it.</summary>
/// <param name="username">The user name as typed; it is trimmed before it is used.</param>
/// <param name="password">The password as typed.</param>
internal sealed class NewAccountSignIn(string username, string password) : SignInWay
{
    private const int MaxUsernameLength = 24;

    private readonly string _username = username?.Trim() ?? string.Empty;

    public override AuthenticationStatus? Refusal =>
        _username.Length < CharacterNameRules.MinLength || _username.Length > MaxUsernameLength ? AuthenticationStatus.UsernameLength
        : !PasswordRules.IsAllowedLength(password) ? AuthenticationStatus.PasswordLength
        : null;

    public override AuthenticationStatus Accepted => AuthenticationStatus.Registered;

    public override async Task<SignInResultEvent> AskAsync(TcpSession tcp, RequestOptions reqOpts, CancellationToken ct)
    {
        using PacketScope<RegisterAccount> lease = PacketFactory<RegisterAccount>.Acquire();
        lease.Value.Username = _username;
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

    public override void Keep(RememberedSignIn signIn, string host, ushort port) => signIn.KeepPassword(host, port, _username, password);
}

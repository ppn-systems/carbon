// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Contracts.Identity.SignIn.S2C;
using Nalix.Abstractions.Primitives;
using Nalix.SDK.Options;
using Nalix.SDK.Transport;

namespace Carbon.Desktop.Networking.Connection;

/// <summary>
/// The sign-in a reconnect repeats: where, and a user name with a password or a remember-me token, in memory only. Any
/// thread calls it; one lock guards it.
/// </summary>
internal sealed class RememberedSignIn
{
    private readonly Lock _lock = new();
    private Bytes32 _token;

    /// <summary>Gets the host of the last successful sign-in.</summary>
    public string Host { get; private set; } = string.Empty;

    /// <summary>Gets the port of the last successful sign-in.</summary>
    public ushort Port { get; private set; }

    /// <summary>Gets the user name of the last typed sign-in.</summary>
    public string Username { get; private set; } = string.Empty;

    /// <summary>Gets the password of the last typed sign-in.</summary>
    public string Password { get; private set; } = string.Empty;

    /// <summary>Gets the remember-me token of the last token sign-in.</summary>
    public Bytes32 Token => _token;

    /// <summary>Gets a value indicating whether there is a sign-in a reconnect can repeat.</summary>
    public bool CanReconnect
    {
        get
        {
            lock (_lock)
            {
                return !string.IsNullOrWhiteSpace(this.Host) && this.Port != 0 &&
                    ((this.Username.Length > 0 && this.Password.Length > 0) || !_token.IsZero);
            }
        }
    }

    /// <summary>Keeps a typed sign-in; a token kept before is wiped.</summary>
    public void KeepPassword(string host, ushort port, string username, string password)
    {
        lock (_lock)
        {
            this.Host = host;
            this.Port = port;
            this.Username = username;
            this.Password = password;
            Bytes32.Wipe(ref _token);
        }
    }

    /// <summary>Keeps a token sign-in; a name and password kept before are dropped.</summary>
    public void KeepToken(string host, ushort port, Bytes32 token)
    {
        lock (_lock)
        {
            this.Host = host;
            this.Port = port;
            this.Username = string.Empty;
            this.Password = string.Empty;
            _token = token;
        }
    }

    /// <summary>Forgets who signed in.</summary>
    public void Forget()
    {
        lock (_lock)
        {
            this.Username = string.Empty;
            this.Password = string.Empty;
            Bytes32.Wipe(ref _token);
        }
    }

    /// <summary>Signs in on <paramref name="tcp"/> as kept: with the password when one is kept, else with the token.</summary>
    public Task<SignInResultEvent> SignInAsync(TcpSession tcp, RequestOptions reqOpts, CancellationToken ct)
    {
        string username;
        string password;
        Bytes32 token;
        lock (_lock)
        {
            (username, password, token) = (this.Username, this.Password, _token);
        }

        return password.Length == 0
            ? SignInRequests.WithTokenAsync(tcp, reqOpts, token, ct)
            : SignInRequests.WithPasswordAsync(tcp, reqOpts, username, password, ct);
    }

    /// <summary>
    /// Takes over a changed password and says whether a new token is wanted. <paramref name="rememberedUsername"/> is the
    /// account the next start signs in to by itself, if any.
    /// </summary>
    public TokenRenewal PasswordChanged(string newPassword, string? rememberedUsername)
    {
        lock (_lock)
        {
            // A typed sign-in reconnects with the password, a token one with its token.
            if (this.Password.Length > 0)
            {
                if (newPassword.Length > 0)
                {
                    this.Password = newPassword;
                    Bytes32.Wipe(ref _token);
                }
            }
            else if (!_token.IsZero)
            {
                return TokenRenewal.ForReconnect;
            }

            return string.Equals(rememberedUsername, this.Username, StringComparison.OrdinalIgnoreCase)
                ? TokenRenewal.ForNextStart
                : TokenRenewal.None;
        }
    }

    /// <summary>Replaces the token a reconnect signs in with.</summary>
    public void ReplaceToken(Bytes32 token)
    {
        lock (_lock)
        {
            this.KeepToken(this.Host, this.Port, token);
        }
    }
}

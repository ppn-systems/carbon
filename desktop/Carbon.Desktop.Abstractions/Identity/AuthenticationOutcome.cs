// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Desktop.Abstractions.Identity;

/// <summary>
/// Result of an asynchronous login or account registration operation against the dedicated server.
/// </summary>
/// <param name="Status">What happened; the screen that shows it makes the words.</param>
/// <param name="AccountId">Authenticated account identifier when <see cref="Succeeded"/> is <see langword="true"/>.</param>
/// <param name="Reason">The server's own code for <see cref="AuthenticationStatus.Refused"/>.</param>
/// <param name="RetryAfter">The wait asked for with <see cref="AuthenticationStatus.ServerBusy"/>; zero when none is named.</param>
public readonly record struct AuthenticationOutcome(
    AuthenticationStatus Status, Guid AccountId = default, string Reason = "", TimeSpan RetryAfter = default)
{
    /// <summary>Gets a value indicating whether authentication succeeded and elevated the session.</summary>
    public bool Succeeded => this.Status is AuthenticationStatus.SignedIn or AuthenticationStatus.Registered;

    /// <summary>
    /// Gets a value indicating whether the server answered that the credentials are not valid, as opposed to the server
    /// being unreachable or refusing for another reason.
    /// </summary>
    public bool CredentialsRejected => this.Status == AuthenticationStatus.InvalidCredentials;
}

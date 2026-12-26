// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Contracts.Identity;
using Nalix.Abstractions.Primitives;

namespace Carbon.Abstractions.Identity;

/// <summary>Signs an account in, by password or by a token the server issued to a device earlier (ADR-037).</summary>
public interface IAccountSignIn
{
    /// <summary>
    /// Authenticates an existing account by username and password, also counting failed
    /// attempts per <paramref name="clientAddress"/> (normalized IP, no port) so one address cannot spray usernames.
    /// </summary>
    Task<AuthOutcome> LoginAsync(string username, string password, ushort protocolVersion, string? clientAddress, CancellationToken ct = default);

    /// <summary>
    /// Issues a remember-me token for an account that just signed in (ADR-037). Only the token's hash is stored.
    /// </summary>
    Task<RememberTokenIssue> IssueRememberTokenAsync(Guid accountId, CancellationToken ct = default);

    /// <summary>
    /// Signs in with a remember-me token: <see cref="AuthStatus.InvalidCredentials"/> for an unknown, expired or revoked
    /// token, <see cref="AuthStatus.Locked"/> for a banned account (ADR-037).
    /// </summary>
    Task<AuthOutcome> LoginWithRememberTokenAsync(Bytes32 token, ushort protocolVersion, CancellationToken ct = default);

    /// <summary>
    /// Revokes a remember-me token so it can never sign in again; revoking an unknown token does nothing (ADR-037).
    /// </summary>
    Task RevokeRememberTokenAsync(Bytes32 token, CancellationToken ct = default);
}

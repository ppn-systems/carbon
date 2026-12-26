// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using System.Threading.Tasks;
using Nalix.Abstractions.Primitives;

namespace Carbon.Abstractions.Identity;

/// <summary>The remember-me tokens a device keeps to sign in again (ADR-037): issued and revoked here.</summary>
public interface IRememberTokens
{
    /// <summary>
    /// Issues a remember-me token for an account that just signed in (ADR-037). Only the token's hash is stored. A
    /// singleplayer world issues none: the token is then zero.
    /// </summary>
    Task<RememberTokenIssue> IssueAsync(Guid accountId, CancellationToken ct = default);

    /// <summary>
    /// Revokes a remember-me token so it can never sign in again; revoking an unknown token does nothing (ADR-037).
    /// </summary>
    Task RevokeAsync(Bytes32 token, CancellationToken ct = default);
}

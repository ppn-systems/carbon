// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Threading;
using System.Threading.Tasks;
using Nalix.Abstractions.Primitives;

namespace Carbon.Abstractions.Persistence;

/// <summary>Store of remember-me token hashes (ADR-037, table <c>remember_tokens</c>).</summary>
public interface IRememberTokenStore
{
    /// <summary>
    /// Stores a new token hash, then keeps only the account's <paramref name="keepPerAccount"/> newest tokens so a
    /// client asking again and again cannot grow the table.
    /// </summary>
    /// <param name="record">The token to store.</param>
    /// <param name="keepPerAccount">How many tokens one account may hold (one per remembered device).</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task that completes when the row is written.</returns>
    Task InsertAsync(RememberTokenRecord record, int keepPerAccount, CancellationToken ct = default);

    /// <summary>Finds a token by its hash, or returns <see langword="null"/> when none is stored.</summary>
    /// <param name="tokenHash">SHA-256 of the token.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The stored token, expired or not.</returns>
    Task<RememberTokenRecord?> FindAsync(Bytes32 tokenHash, CancellationToken ct = default);

    /// <summary>
    /// Gets whether the database still holds the token, past any cache: a password change revokes tokens in its own
    /// transaction (ADR-127 D4), which a cache learns of only afterwards.
    /// </summary>
    /// <param name="tokenHash">SHA-256 of the token.</param>
    /// <param name="ct">Cancellation token.</param>
    Task<bool> IsStoredAsync(Bytes32 tokenHash, CancellationToken ct = default);

    /// <summary>Deletes a token by its hash; deleting a missing token is not an error.</summary>
    /// <param name="tokenHash">SHA-256 of the token.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns><see langword="true"/> when a row was deleted.</returns>
    Task<bool> DeleteAsync(Bytes32 tokenHash, CancellationToken ct = default);

    /// <summary>Revokes every remembered sign-in token belonging to <paramref name="accountId"/> (e.g. on ban, ADR-065).</summary>
    Task<int> RevokeAccountAsync(System.Guid accountId, CancellationToken ct = default);
}

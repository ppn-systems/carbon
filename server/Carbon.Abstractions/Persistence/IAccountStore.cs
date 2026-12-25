// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Security;

namespace Carbon.Abstractions.Persistence;

/// <summary>
/// Native AOT persistence store for player accounts.
/// </summary>
public interface IAccountStore
{
    /// <summary>
    /// Finds an account by invariant normalized username.
    /// </summary>
    /// <param name="normalizedUsername">Uppercase trimmed username.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The account record if found; otherwise <see langword="null"/>.</returns>
    Task<AccountRecord?> FindByUsernameAsync(string normalizedUsername, CancellationToken ct = default);

    /// <summary>
    /// Finds an account by its identifier (remember-me sign-in re-checks the account, ADR-037).
    /// </summary>
    /// <param name="accountId">Account identifier.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The account record if found; otherwise <see langword="null"/>.</returns>
    Task<AccountRecord?> FindByIdAsync(System.Guid accountId, CancellationToken ct = default);

    /// <summary>
    /// Finds an account as the database holds it now, past any cache: a sign-in asks at the moment it answers, so that a
    /// ban, a change of role or a change of password made meanwhile counts (ADR-131).
    /// </summary>
    /// <param name="accountId">Account identifier.</param>
    /// <param name="ct">Cancellation token.</param>
    Task<AccountRecord?> FindStoredByIdAsync(System.Guid accountId, CancellationToken ct = default) => this.FindByIdAsync(accountId, ct);

    /// <summary>
    /// Inserts a new account record if the normalized username is not already taken.
    /// </summary>
    /// <param name="account">Account to insert.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns><see langword="true"/> if created; <see langword="false"/> if a duplicate username existed.</returns>
    Task<bool> TryCreateAsync(AccountRecord account, CancellationToken ct = default);

    /// <summary>
    /// Updates <see cref="AccountRecord.IsBanned"/> for <paramref name="accountId"/> and evicts caches (ADR-065).
    /// </summary>
    Task<bool> SetBannedAsync(System.Guid accountId, bool isBanned, CancellationToken ct = default);

    /// <summary>
    /// Updates <see cref="AccountRecord.RoleId"/> for <paramref name="accountId"/> and evicts caches (ADR-065).
    /// </summary>
    Task<bool> SetRoleAsync(System.Guid accountId, string roleId, CancellationToken ct = default);

    /// <summary>
    /// Writes a new password verifier and deletes every remember-me token of the account in one transaction
    /// (ADR-127 D4), but only while <paramref name="expected"/> is still the stored one.
    /// </summary>
    /// <returns><see langword="false"/>, having changed nothing, when the account is gone or its password changed meanwhile.</returns>
    Task<bool> TryChangePasswordAsync(
        System.Guid accountId,
        PasswordVerifier expected,
        PasswordVerifier verifier,
        CancellationToken ct = default);

    /// <summary>
    /// Replaces the verifier of an unchanged password, leaving the remember-me tokens alone, but only while
    /// <paramref name="expected"/> is still the stored one (ADR-131).
    /// </summary>
    /// <returns><see langword="false"/>, having changed nothing, when the account is gone or its verifier changed meanwhile.</returns>
    Task<bool> TryRenewPasswordAsync(
        System.Guid accountId,
        PasswordVerifier expected,
        PasswordVerifier renewed,
        CancellationToken ct = default);
}

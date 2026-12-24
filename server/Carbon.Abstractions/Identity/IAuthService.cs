// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Contracts.Identity;
using Nalix.Abstractions.Primitives;

namespace Carbon.Abstractions.Identity;

/// <summary>
/// Application identity service handling registration, login, and character roster management.
/// </summary>
public interface IAuthService
{
    /// <summary>
    /// Probes whether a unified profile name is available, registered, or online without authenticating (ADR-075).
    /// </summary>
    Task<ProfileAvailability> CheckProfileStatusAsync(
        string profileName,
        ushort protocolVersion,
        string? clientAddress,
        Func<Guid, bool> isAccountOnline,
        CancellationToken ct = default);

    /// <summary>
    /// Registers a new account and hashes its password.
    /// </summary>
    Task<AuthOutcome> RegisterAsync(string username, string password, ushort protocolVersion, string? clientAddress, CancellationToken ct = default);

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

    /// <summary>
    /// Changes the account's password, or with an empty <paramref name="newPassword"/> only signs its devices out
    /// (ADR-127). On <see cref="PasswordChangeCode.Ok"/> no remembered sign-in is left; closing the live sessions is the
    /// caller's part.
    /// </summary>
    Task<PasswordChangeCode> ChangePasswordAsync(
        Guid accountId,
        string currentPassword,
        string newPassword,
        string? clientAddress,
        CancellationToken ct = default);

    /// <summary>Revokes every remember-me token of the account, among them one issued while its sessions were being closed.</summary>
    Task RevokeRememberTokensAsync(Guid accountId, CancellationToken ct = default);

    /// <summary>
    /// Lists all characters belonging to the authenticated account.
    /// </summary>
    Task<IReadOnlyList<CharacterRecord>> ListCharactersAsync(Guid accountId, CancellationToken ct = default);

    /// <summary>
    /// Creates a new classless character with an empty bag at the world's starter spawn tile (ADR-030). Fails with
    /// <c>invalid_look</c> when <paramref name="look"/> names a race, body type or option choice <c>races.json</c> does
    /// not define (ADR-042).
    /// </summary>
    Task<CharacterCreateOutcome> CreateCharacterAsync(
        Guid accountId,
        string characterName,
        CharacterLook look,
        float spawnX,
        float spawnY,
        CancellationToken ct = default);

    /// <summary>
    /// Loads a character belonging to <paramref name="accountId"/>, or returns <see langword="null"/> when unauthorized.
    /// </summary>
    Task<CharacterRecord?> FindOwnedCharacterAsync(Guid accountId, Guid characterId, CancellationToken ct = default);
}

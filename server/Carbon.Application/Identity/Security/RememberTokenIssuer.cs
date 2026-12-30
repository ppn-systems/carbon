// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Identity;
using Carbon.Abstractions.Persistence.Identity;
using Carbon.Application.Data.Stores.Identity;
using Carbon.Contracts.Identity.SignIn;
using Nalix.Abstractions.Primitives;
using Nalix.Codec.Security.Hashing;
using Nalix.Codec.Security.Primitives;
using Nalix.Environment.Random;

namespace Carbon.Application.Identity.Security;

/// <summary>
/// Remember-me tokens (ADR-037): issues a random token per device, keeps only its Keccak-256 digest, signs in with it until it
/// expires, and revokes it.
/// </summary>
public sealed class RememberTokenIssuer : IRememberTokens
{
    /// <summary>Remember-me tokens one account may hold, one per remembered device; the oldest is dropped (ADR-037).</summary>
    public const int MaxRememberTokensPerAccount = 10;

    /// <summary>How long a remember-me token signs in before the player must type the password again (ADR-037).</summary>
    public static readonly TimeSpan RememberTokenLifetime = TimeSpan.FromDays(30);

    private readonly RememberTokenStore _tokens;
    private readonly AccountStore _accounts;
    private readonly TimeProvider _time;
    private readonly IWorldDoor _door;

    /// <summary>Initializes a new instance of the <see cref="RememberTokenIssuer"/> class.</summary>
    /// <param name="tokens">Where the token digests are kept.</param>
    /// <param name="accounts">The account a token signs in, read fresh.</param>
    /// <param name="time">The clock a token expires on.</param>
    /// <param name="door">The owner of a local world has no token (ADR-203 D3).</param>
    public RememberTokenIssuer(RememberTokenStore tokens, AccountStore accounts, TimeProvider time, IWorldDoor door)
    {
        _tokens = tokens ?? throw new ArgumentNullException(nameof(tokens));
        _accounts = accounts ?? throw new ArgumentNullException(nameof(accounts));
        _time = time ?? throw new ArgumentNullException(nameof(time));
        _door = door ?? throw new ArgumentNullException(nameof(door));
    }

    /// <inheritdoc/>
    public async Task<RememberTokenIssue> IssueAsync(Guid accountId, CancellationToken ct = default)
    {
        if (accountId == Guid.Empty)
        {
            throw new ArgumentException("A remember-me token needs a signed-in account.", nameof(accountId));
        }

        if (_door.IsLocalWorld &&
            (await _accounts.FindByIdAsync(accountId, ct).ConfigureAwait(false) is not { } account || _door.IsOwnerName(account.Username)))
        {
            return new RememberTokenIssue(Bytes32.Zero, default);
        }

        Span<byte> random = stackalloc byte[Bytes32.Size];
        Csprng.Fill(random);
        Bytes32 token = new(random);
        MemorySecurity.ZeroMemory(random);
        DateTimeOffset expires = _time.GetUtcNow() + RememberTokenLifetime;
        await _tokens
            .InsertAsync(new RememberTokenRecord(HashToken(token), accountId, expires), MaxRememberTokensPerAccount, ct)
            .ConfigureAwait(false);
        return new RememberTokenIssue(token, expires);
    }

    /// <summary>Signs in the account of a token that is stored and has not expired.</summary>
    public async Task<AuthOutcome> LoginAsync(Bytes32 token, CancellationToken ct)
    {
        if (token.IsZero)
        {
            return new AuthOutcome(AuthStatus.InvalidCredentials, Guid.Empty);
        }

        Bytes32 hash = HashToken(token);
        RememberTokenRecord? stored = await _tokens.FindAsync(hash, ct).ConfigureAwait(false);
        if (stored is null)
        {
            return new AuthOutcome(AuthStatus.InvalidCredentials, Guid.Empty);
        }

        if (stored.ExpiresAtUtc <= _time.GetUtcNow())
        {
            _ = await _tokens.DeleteAsync(hash, ct).ConfigureAwait(false);
            return new AuthOutcome(AuthStatus.InvalidCredentials, Guid.Empty);
        }

        AccountRecord? account = await _accounts.FindStoredByIdAsync(stored.AccountId, ct).ConfigureAwait(false);
        if (account is null)
        {
            _ = await _tokens.DeleteAsync(hash, ct).ConfigureAwait(false);
            return new AuthOutcome(AuthStatus.InvalidCredentials, Guid.Empty);
        }

        // The password may have been changed since the token was found, perhaps in a cache (ADR-127 D5).
        if (!await _tokens.IsStoredAsync(hash, ct).ConfigureAwait(false))
        {
            return new AuthOutcome(AuthStatus.InvalidCredentials, Guid.Empty);
        }

        return SignInOutcome.For(account);
    }

    /// <inheritdoc/>
    public async Task RevokeAsync(Bytes32 token, CancellationToken ct = default)
    {
        if (token.IsZero)
        {
            return;
        }

        _ = await _tokens.DeleteAsync(HashToken(token), ct).ConfigureAwait(false);
    }

    /// <summary>Keccak-256 of the token: the only form of a remember-me token the server keeps.</summary>
    private static Bytes32 HashToken(Bytes32 token) => Keccak256.HashDataToFixed(token.AsSpan());
}

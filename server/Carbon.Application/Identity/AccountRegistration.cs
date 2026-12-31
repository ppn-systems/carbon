// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Identity;
using Carbon.Abstractions.Persistence.Identity;
using Carbon.Abstractions.Security;
using Carbon.Abstractions.World.Lifecycle;
using Carbon.Application.Data.Stores.Identity;
using Carbon.Application.Identity.Passwords;
using Carbon.Application.Identity.Security;
using Carbon.Contracts.Common.Wire;
using Carbon.Contracts.Identity.Characters;
using Carbon.Contracts.Identity.Passwords;
using Carbon.Contracts.Identity.Profiles;
using Carbon.Contracts.Identity.SignIn;

namespace Carbon.Application.Identity;

/// <summary>Registers accounts, within the budget of the client's address, and says whether a name is free (ADR-075).</summary>
public sealed class AccountRegistration : IAccountRegistration
{
    private readonly AccountStore _accounts;
    private readonly CharacterStore _characters;
    private readonly IPasswordHasher _hasher;
    private readonly PasswordHashGate _hashGate;
    private readonly LoginRateLimiter _throttle;
    private readonly IWorldDoor _door;
    private readonly ShutdownDoors _doors;
    private readonly TimeProvider _time;

    /// <summary>Initializes a new instance of the <see cref="AccountRegistration"/> class.</summary>
    /// <param name="accounts">The account store.</param>
    /// <param name="characters">The character store: a name a character has is taken too.</param>
    /// <param name="hasher">The password hasher.</param>
    /// <param name="hashGate">The gate every password hash runs behind.</param>
    /// <param name="throttle">The limits sign-in counts in, which hold the registration budget too.</param>
    /// <param name="door">A shut local world registers nobody, and its owner's name is never registered (ADR-203 D3).</param>
    /// <param name="doors">The doors a stopping server closes; while closed, nobody new registers.</param>
    /// <param name="time">The clock the windows run on.</param>
    public AccountRegistration(
        AccountStore accounts,
        CharacterStore characters,
        IPasswordHasher hasher,
        PasswordHashGate hashGate,
        LoginRateLimiter throttle,
        IWorldDoor door,
        ShutdownDoors doors,
        TimeProvider time)
    {
        _accounts = accounts ?? throw new ArgumentNullException(nameof(accounts));
        _characters = characters ?? throw new ArgumentNullException(nameof(characters));
        _hasher = hasher ?? throw new ArgumentNullException(nameof(hasher));
        _hashGate = hashGate ?? throw new ArgumentNullException(nameof(hashGate));
        _throttle = throttle ?? throw new ArgumentNullException(nameof(throttle));
        _door = door ?? throw new ArgumentNullException(nameof(door));
        _doors = doors ?? throw new ArgumentNullException(nameof(doors));
        _time = time ?? throw new ArgumentNullException(nameof(time));
    }

    /// <inheritdoc/>
    public async Task<ProfileAvailability> CheckProfileStatusAsync(
        string profileName,
        ushort protocolVersion,
        string? clientAddress,
        Func<Guid, bool> isAccountOnline,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(isAccountOnline);

        if (!_door.AdmitsGuests)
        {
            return ProfileAvailability.Locked;
        }

        if (protocolVersion != WireProtocol.Version)
        {
            return ProfileAvailability.ProtocolMismatch;
        }

        DateTimeOffset now = _time.GetUtcNow();
        string? address = string.IsNullOrWhiteSpace(clientAddress) ? null : clientAddress;
        if (_throttle.IsAddressLocked(address, now))
        {
            return ProfileAvailability.Locked;
        }

        string trimmed = profileName?.Trim() ?? string.Empty;
        if (!CharacterNameRules.IsValid(trimmed))
        {
            return ProfileAvailability.InvalidName;
        }

        if (_door.IsOwnerName(trimmed))
        {
            return ProfileAvailability.NameTaken;
        }

        AccountRecord? existing = await _accounts.FindByUsernameAsync(trimmed.ToUpperInvariant(), ct).ConfigureAwait(false);
        if (existing is not null)
        {
            if (existing.IsBanned)
            {
                return ProfileAvailability.Locked;
            }

            return isAccountOnline(existing.Id)
                ? ProfileAvailability.Online
                : ProfileAvailability.Registered;
        }

        return await _characters.ExistsByNameAsync(trimmed, ct).ConfigureAwait(false)
            ? ProfileAvailability.NameTaken
            : ProfileAvailability.Available;
    }

    /// <inheritdoc/>
    public async Task<AuthOutcome> RegisterAsync(string username, string password, ushort protocolVersion, string? clientAddress, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(username);

        if (!_door.AdmitsGuests)
        {
            return new AuthOutcome(AuthStatus.InvalidCredentials, Guid.Empty);
        }

        if (protocolVersion != WireProtocol.Version)
        {
            return new AuthOutcome(AuthStatus.ProtocolMismatch, Guid.Empty);
        }

        if (_doors.IsClosed)
        {
            return new AuthOutcome(AuthStatus.ServerClosing, Guid.Empty);
        }

        if (!AccountNameRules.IsValid(username) || string.IsNullOrEmpty(password) || !PasswordRules.IsAllowedLength(password))
        {
            return new AuthOutcome(AuthStatus.InvalidInput, Guid.Empty);
        }

        string trimmed = username.Trim();
        string normalized = trimmed.ToUpperInvariant();
        if (_door.IsOwnerName(trimmed))
        {
            return new AuthOutcome(AuthStatus.AccountExists, Guid.Empty);
        }

        // A taken name is answered before the hash, so it costs no hashing time and none of the address's budget.
        if (await _accounts.FindByUsernameAsync(normalized, ct).ConfigureAwait(false) is not null)
        {
            return new AuthOutcome(AuthStatus.AccountExists, Guid.Empty);
        }

        string? address = string.IsNullOrWhiteSpace(clientAddress) ? null : clientAddress;
        if (!_throttle.TrySpendRegistration(address, _time.GetUtcNow()))
        {
            return new AuthOutcome(AuthStatus.Locked, Guid.Empty);
        }

        PasswordVerifier verifier = await _hashGate.RunAsync(() => _hasher.Hash(password), ct).ConfigureAwait(false);

        AccountRecord account = new(
            Guid.NewGuid(),
            trimmed,
            normalized,
            verifier,
            _time.GetUtcNow(),
            IsBanned: false);

        bool created = await _accounts.TryCreateAsync(account, ct).ConfigureAwait(false);
        return created
            ? new AuthOutcome(AuthStatus.Ok, account.Id, account.RoleId, account.Username)
            : new AuthOutcome(AuthStatus.AccountExists, Guid.Empty);
    }
}

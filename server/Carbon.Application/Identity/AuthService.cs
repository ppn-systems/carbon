// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Identity;
using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.Security;
using Carbon.Abstractions.World;
using Carbon.Contracts.Common;
using Carbon.Contracts.Identity;
using Carbon.Items.Catalog;
using Carbon.Progression.Races;
using Nalix.Abstractions.Primitives;
using Nalix.Codec.Security.Hashing;
using Nalix.Codec.Security.Primitives;
using Carbon.Progression.Config;
using Microsoft.Extensions.Logging;

namespace Carbon.Application.Identity;

/// <summary>
/// Application identity service implementing account registration, password verification,
/// and character creation without persistence-driver or transport coupling.
/// </summary>
public sealed class AuthService : IAuthService, IDisposable
{
    private readonly IAccountStore _accounts;
    private readonly ICharacterStore _characters;
    private readonly IPasswordHasher _hasher;
    private readonly TimeProvider _time;
    private readonly LoginRateLimiter _throttle;
    private readonly LoginAttemptGate _attempts;
    private readonly RememberTokenIssuer _rememberTokens;
    private readonly CharacterCreator _creator;
    private readonly Func<RaceCatalog> _races;
    private readonly Lazy<PasswordVerifier> _unknownNameVerifier;
    private readonly PasswordRenewal _renewal;
    private readonly SingleplayerAuthOptions _singleplayer;
    private readonly PasswordHashGate _hashGate;
    private readonly bool _ownsHashGate;

    /// <summary>
    /// Gets the review items granted to new characters. Set only by Debug hosts from the <c>CARBON_DEBUG_*</c> options
    /// (screenshot review); <see cref="DebugStarterKit.None"/> otherwise.
    /// </summary>
    public DebugStarterKit DebugKit { get; init; } = DebugStarterKit.None;

    /// <summary>Gets the doors a stopping server closes; while closed, nobody new signs in.</summary>
    public ShutdownDoors Doors { get; init; } = new();

    /// <summary>Gets the accounts <c>/kick</c> keeps out; neither a password nor a remembered token signs them in.</summary>
    public KickedAccounts Kicked { get; }

    /// <summary>
    /// Initializes a new instance of the <see cref="AuthService"/> class.
    /// </summary>
    /// <param name="accounts">Account repository.</param>
    /// <param name="characters">Character repository.</param>
    /// <param name="hasher">Password hashing service.</param>
    /// <param name="time">Time provider (defaults to <see cref="TimeProvider.System"/>).</param>
    /// <param name="itemRules">
    /// Returns the item rules new characters' starting stats are computed with (the world's current rules, so a hot reload
    /// applies); defaults to the shipped item tables.
    /// </param>
    /// <param name="progression">Returns the world's current progression tuning; defaults to the shipped <c>progression.json</c>.</param>
    /// <param name="rememberTokens">
    /// Store of remember-me token hashes (ADR-037). The host passes its database store; the in-memory default serves
    /// tests and forgets every token on restart.
    /// </param>
    /// <param name="races">Returns the world's current race catalog; defaults to the shipped <c>races.json</c> (ADR-042).</param>
    /// <param name="singleplayer">Optional singleplayer host authentication isolation settings (ADR-064).</param>
    /// <param name="maxRegistrationsPerAddress">
    /// Accounts one client address may register in ten minutes; 0 sets no limit.
    /// </param>
    /// <param name="attempts">The sign-in throttle, shared with <see cref="PasswordChangeService"/>; its own when omitted.
    /// A shared one brings its own registration limit.</param>
    /// <param name="hashGate">The gate password hashing runs behind, shared likewise; its own when omitted.</param>
    /// <param name="logger">Log of a password that could not be hashed again (ADR-131).</param>
    public AuthService(
        IAccountStore accounts,
        ICharacterStore characters,
        IPasswordHasher hasher,
        TimeProvider? time = null,
        Func<ItemRules>? itemRules = null,
        Func<ProgressionConfig>? progression = null,
        IRememberTokenStore? rememberTokens = null,
        Func<RaceCatalog>? races = null,
        SingleplayerAuthOptions? singleplayer = null,
        int maxRegistrationsPerAddress = RegistrationLimits.DefaultPerAddress,
        LoginAttemptGate? attempts = null,
        PasswordHashGate? hashGate = null,
        ILogger? logger = null)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(maxRegistrationsPerAddress);
        _accounts = accounts ?? throw new ArgumentNullException(nameof(accounts));
        _characters = characters ?? throw new ArgumentNullException(nameof(characters));
        _hasher = hasher ?? throw new ArgumentNullException(nameof(hasher));
        _time = time ?? TimeProvider.System;
        _attempts = attempts ?? new LoginAttemptGate(new LoginRateLimiter(maxRegistrationsPerAddress), _time);
        _throttle = _attempts.Limiter;
        _ownsHashGate = hashGate is null;
        _hashGate = hashGate ?? new PasswordHashGate();
        _singleplayer = singleplayer ?? SingleplayerAuthOptions.Disabled;
        this.Kicked = new KickedAccounts(_time);
        _rememberTokens = new RememberTokenIssuer(rememberTokens ?? NullRememberTokenStore.Instance, _accounts, _time);
        _renewal = new PasswordRenewal(_accounts, _hasher, _hashGate, logger);
        _unknownNameVerifier = new Lazy<PasswordVerifier>(() => _hasher.Hash(Guid.NewGuid().ToString("N")));
        if (itemRules is null)
        {
            ItemRules defaults = ItemRules.LoadShippedDefaults();
            itemRules = () => defaults;
        }

        if (progression is null)
        {
            ProgressionConfig defaults = ProgressionConfig.LoadShippedDefaults();
            progression = () => defaults;
        }

        if (races is null)
        {
            RaceCatalog defaults = RaceCatalog.LoadShippedDefaults();
            races = () => defaults;
        }

        _races = races;
        _creator = new CharacterCreator(_characters, _time, itemRules, progression, races);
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

        if (_singleplayer.Enabled)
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
        if (_singleplayer.Enabled)
        {
            return new AuthOutcome(AuthStatus.InvalidCredentials, Guid.Empty);
        }

        if (protocolVersion != WireProtocol.Version)
        {
            return new AuthOutcome(AuthStatus.ProtocolMismatch, Guid.Empty);
        }

        if (this.Doors.IsClosed)
        {
            return new AuthOutcome(AuthStatus.ServerClosing, Guid.Empty);
        }

        if (!IsValidIdentifier(username, CharacterNameRules.MinLength, MaxUsernameLength) || string.IsNullOrEmpty(password) || !PasswordRules.IsAllowedLength(password))
        {
            return new AuthOutcome(AuthStatus.InvalidInput, Guid.Empty);
        }

        string trimmed = username.Trim();
        string normalized = trimmed.ToUpperInvariant();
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

    /// <inheritdoc/>
    public async Task<AuthOutcome> LoginAsync(string username, string password, ushort protocolVersion, string? clientAddress, CancellationToken ct = default)
    {
        if (protocolVersion != WireProtocol.Version)
        {
            return new AuthOutcome(AuthStatus.ProtocolMismatch, Guid.Empty);
        }

        if (this.Doors.IsClosed)
        {
            return new AuthOutcome(AuthStatus.ServerClosing, Guid.Empty);
        }

        if (_singleplayer.Enabled)
        {
            return await this.LoginSingleplayerAsync(username, password, ct).ConfigureAwait(false);
        }

        if (string.IsNullOrWhiteSpace(username) || string.IsNullOrEmpty(password) || password.Length > PasswordRules.MaxLength)
        {
            return new AuthOutcome(AuthStatus.InvalidInput, Guid.Empty);
        }

        DateTimeOffset now = _time.GetUtcNow();
        string? address = string.IsNullOrWhiteSpace(clientAddress) ? null : clientAddress;
        if (_throttle.IsAddressLocked(address, now))
        {
            // Rejected before the lookup and the hash: an address spraying usernames costs the server nothing.
            return new AuthOutcome(AuthStatus.Locked, Guid.Empty);
        }

        string normalized = username.Trim().ToUpperInvariant();
        AccountRecord? existing = await _accounts.FindByUsernameAsync(normalized, ct).ConfigureAwait(false);
        if (existing is null)
        {
            using IDisposable? guess = await _attempts.AdmitAsync(accountId: null, address, ct).ConfigureAwait(false);
            if (guess is null)
            {
                return new AuthOutcome(AuthStatus.Locked, Guid.Empty);
            }

            // Checked against a verifier nobody can open, so an unknown username takes as long as a wrong password (audit SEC-2).
            _ = await _hashGate.RunAsync(() => _hasher.Verify(password, _unknownNameVerifier.Value), ct).ConfigureAwait(false);
            _throttle.RecordAddressFailure(address, now);
            return new AuthOutcome(AuthStatus.InvalidCredentials, Guid.Empty);
        }

        if (existing.IsBanned)
        {
            return new AuthOutcome(AuthStatus.Locked, Guid.Empty);
        }

        // Refused before hashing, so brute force past the limit costs the server nothing.
        using IDisposable? attempt = await _attempts.AdmitAsync(existing.Id, address, ct).ConfigureAwait(false);
        if (attempt is null)
        {
            return new AuthOutcome(AuthStatus.Locked, Guid.Empty);
        }

        PasswordVerifier checkedVerifier = existing.PasswordVerifier;
        PasswordCheck check = await this.CheckPasswordAsync(password, checkedVerifier, ct).ConfigureAwait(false);

        // The password may have been changed while this one was being hashed (ADR-127 D5), and the value may only have
        // been renewed by another sign-in (ADR-131): a value that changed is checked again.
        AccountRecord? current = check == PasswordCheck.Wrong
            ? null
            : await _accounts.FindStoredByIdAsync(existing.Id, ct).ConfigureAwait(false);
        if (current is not null && !current.PasswordVerifier.Equals(checkedVerifier))
        {
            checkedVerifier = current.PasswordVerifier;
            check = await this.CheckPasswordAsync(password, checkedVerifier, ct).ConfigureAwait(false);
        }

        if (check == PasswordCheck.Wrong)
        {
            _throttle.RecordAccountFailure(existing.Id, address, now);
            _throttle.RecordAddressFailure(address, now);
            return new AuthOutcome(AuthStatus.InvalidCredentials, Guid.Empty);
        }

        if (current is null)
        {
            return new AuthOutcome(AuthStatus.InvalidCredentials, Guid.Empty);
        }

        _throttle.ClearAccount(existing.Id, address);
        AuthOutcome outcome = this.RefuseKicked(SignInOutcome.For(current));
        if (check == PasswordCheck.RightButCheap && outcome.Status == AuthStatus.Ok)
        {
            _renewal.Start(current.Id, password, checkedVerifier);
        }

        return outcome;
    }

    private Task<PasswordCheck> CheckPasswordAsync(string password, PasswordVerifier verifier, CancellationToken ct) =>
        _hashGate.RunAsync(() => _hasher.Verify(password, verifier), ct);

    /// <inheritdoc/>
    public Task<RememberTokenIssue> IssueRememberTokenAsync(Guid accountId, CancellationToken ct = default) =>
        _singleplayer.Enabled
            ? Task.FromResult(new RememberTokenIssue(Bytes32.Zero, default))
            : _rememberTokens.IssueAsync(accountId, ct);

    /// <inheritdoc/>
    public Task<AuthOutcome> LoginWithRememberTokenAsync(Bytes32 token, ushort protocolVersion, CancellationToken ct = default) =>
        _singleplayer.Enabled
            ? Task.FromResult(new AuthOutcome(AuthStatus.InvalidCredentials, Guid.Empty))
            : protocolVersion != WireProtocol.Version
                ? Task.FromResult(new AuthOutcome(AuthStatus.ProtocolMismatch, Guid.Empty))
                : this.Doors.IsClosed
                    ? Task.FromResult(new AuthOutcome(AuthStatus.ServerClosing, Guid.Empty))
                    : this.LoginWithStoredTokenAsync(token, ct);

    private async Task<AuthOutcome> LoginWithStoredTokenAsync(Bytes32 token, CancellationToken ct) =>
        this.RefuseKicked(await _rememberTokens.LoginAsync(token, ct).ConfigureAwait(false));

    // Locked is the answer at which the client stops signing in by itself. Asked only once the credentials held, so a
    // stranger learns nothing from it.
    private AuthOutcome RefuseKicked(AuthOutcome outcome) =>
        outcome.Status == AuthStatus.Ok && this.Kicked.Contains(outcome.AccountId)
            ? new AuthOutcome(AuthStatus.Locked, Guid.Empty)
            : outcome;

    /// <inheritdoc/>
    public Task RevokeRememberTokenAsync(Bytes32 token, CancellationToken ct = default) =>
        _rememberTokens.RevokeAsync(token, ct);

    /// <inheritdoc/>
    public Task<IReadOnlyList<CharacterRecord>> ListCharactersAsync(Guid accountId, CancellationToken ct = default) =>
        _characters.ListByAccountAsync(accountId, ct);

    /// <inheritdoc/>
    public Task<CharacterCreateOutcome> CreateCharacterAsync(
        Guid accountId,
        string characterName,
        CharacterLook look,
        float spawnX,
        float spawnY,
        CancellationToken ct = default) =>
        characterName is null
            ? Task.FromResult(new CharacterCreateOutcome(false, "invalid_name", null))
            : _creator.CreateAsync(accountId, characterName, look, spawnX, spawnY, this.DebugKit, ct);

    /// <inheritdoc/>
    public async Task<CharacterRecord?> FindOwnedCharacterAsync(Guid accountId, Guid characterId, CancellationToken ct = default)
    {
        CharacterRecord? character = await _characters.FindByIdAsync(characterId, ct).ConfigureAwait(false);
        return character is not null && character.AccountId == accountId ? character : null;
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        if (_ownsHashGate)
        {
            _hashGate.Dispose();
        }
    }

    private async Task<AuthOutcome> LoginSingleplayerAsync(string username, string password, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(username) || string.IsNullOrEmpty(password) || string.IsNullOrWhiteSpace(_singleplayer.Secret))
        {
            return new AuthOutcome(AuthStatus.InvalidCredentials, Guid.Empty);
        }

        Span<byte> expectedDigest = stackalloc byte[32];
        Span<byte> actualDigest = stackalloc byte[32];
        HashUtf8Keccak256(_singleplayer.Secret.AsSpan(), expectedDigest);
        HashUtf8Keccak256(password.AsSpan(), actualDigest);
        bool secretMatches = BitwiseOperations.FixedTimeEquals(expectedDigest, actualDigest);
        string localUsername = _singleplayer.LocalUsername.Trim();
        bool usernameMatches = string.Equals(username.Trim(), localUsername, StringComparison.Ordinal);
        if (!secretMatches || !usernameMatches)
        {
            return new AuthOutcome(AuthStatus.InvalidCredentials, Guid.Empty);
        }

        string normalized = localUsername.ToUpperInvariant();
        AccountRecord? account = await _accounts.FindByUsernameAsync(normalized, ct).ConfigureAwait(false);
        if (account is null)
        {
            AccountRecord createdRecord = new(
                Guid.NewGuid(),
                localUsername,
                normalized,
                _unknownNameVerifier.Value,
                _time.GetUtcNow(),
                IsBanned: false);
            _ = await _accounts.TryCreateAsync(createdRecord, ct).ConfigureAwait(false);
            account = await _accounts.FindByUsernameAsync(normalized, ct).ConfigureAwait(false);
            if (account is null)
            {
                return new AuthOutcome(AuthStatus.InvalidCredentials, Guid.Empty);
            }
        }

        AccountRecord? stored = await _accounts.FindStoredByIdAsync(account.Id, ct).ConfigureAwait(false);
        return stored is null
            ? new AuthOutcome(AuthStatus.InvalidCredentials, Guid.Empty)
            : SignInOutcome.For(stored);
    }

    private static void HashUtf8Keccak256(ReadOnlySpan<char> value, Span<byte> destination)
    {
        int maxBytes = Encoding.UTF8.GetMaxByteCount(value.Length);
        Span<byte> buffer = maxBytes <= 256 ? stackalloc byte[256] : new byte[maxBytes];
        int written = Encoding.UTF8.GetBytes(value, buffer);
        _ = Keccak256.TryHashData(buffer[..written], destination);
    }

    /// <summary>The longest name an account may have.</summary>
    internal const int MaxUsernameLength = 24;

    /// <summary>Gets whether an account username is ASCII letters, digits or underscores within the bounds (2 to 24 at registration; character names use <see cref="CharacterNameRules"/>).</summary>
    internal static bool IsValidIdentifier(string? value, int minLen, int maxLen)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return false;
        }

        string trimmed = value.Trim();
        if (trimmed.Length < minLen || trimmed.Length > maxLen)
        {
            return false;
        }

        for (int i = 0; i < trimmed.Length; i++)
        {
            char c = trimmed[i];
            bool ok = c is (>= 'a' and <= 'z') or (>= 'A' and <= 'Z') or (>= '0' and <= '9') or '_';
            if (!ok)
            {
                return false;
            }
        }

        return true;
    }

    private sealed class NullRememberTokenStore : IRememberTokenStore
    {
        public static readonly NullRememberTokenStore Instance = new();

        public Task InsertAsync(RememberTokenRecord record, int keepPerAccount, CancellationToken ct = default) => Task.CompletedTask;

        public Task<RememberTokenRecord?> FindAsync(Bytes32 tokenHash, CancellationToken ct = default) => Task.FromResult<RememberTokenRecord?>(null);

        public Task<bool> IsStoredAsync(Bytes32 tokenHash, CancellationToken ct = default) => Task.FromResult(false);

        public Task<bool> DeleteAsync(Bytes32 tokenHash, CancellationToken ct = default) => Task.FromResult(false);

        public Task<int> RevokeAccountAsync(Guid accountId, CancellationToken ct = default) => Task.FromResult(0);
    }
}

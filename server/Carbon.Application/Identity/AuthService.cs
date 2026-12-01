// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Configuration;
using Carbon.Abstractions.Identity;
using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.Security;
using Carbon.Contracts.Common;
using Carbon.Contracts.Entities;
using Carbon.Contracts.Identity;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using Carbon.Items.Enchanting;
using Carbon.Items.Progression;
using Carbon.Items.Races;
using Carbon.Items.Serialization;
using Nalix.Abstractions.Primitives;

namespace Carbon.Application.Identity;

/// <summary>
/// Application identity service implementing account registration, password verification,
/// and character creation without persistence-driver or transport coupling.
/// </summary>
public sealed class AuthService : IAuthService, IDisposable
{
    /// <summary>Maximum number of characters permitted per account.</summary>
    public const int MaxCharactersPerAccount = 4;

    /// <summary>Maximum accepted password length, for both registration and login.</summary>
    public const int MaxPasswordLength = 128;

    /// <summary>Failed logins allowed per account within <see cref="LoginFailureWindow"/> before it is locked.</summary>
    public const int MaxFailedLoginsPerWindow = 5;

    /// <summary>Window over which failed logins are counted; a locked account unlocks when it expires.</summary>
    public static readonly TimeSpan LoginFailureWindow = TimeSpan.FromMinutes(5);

    /// <summary>
    /// Failed logins allowed per client address within <see cref="LoginFailureWindow"/>, across all usernames, before
    /// that address is refused. Higher than the per-account limit so players behind one NAT are not locked out together.
    /// </summary>
    public const int MaxFailedLoginsPerAddressWindow = 20;

    /// <summary>Upper bound on tracked client addresses; expired entries are pruned when it is exceeded.</summary>
    public const int MaxTrackedAddresses = 50_000;

    /// <summary>Upper bound on tracked account failure windows; expired entries are pruned when it is exceeded.</summary>
    public const int MaxTrackedAccounts = 50_000;

    /// <summary>Remember-me tokens one account may hold, one per remembered device; the oldest is dropped (ADR-037).</summary>
    public const int MaxRememberTokensPerAccount = 10;

    /// <summary>How long a remember-me token signs in before the player must type the password again (ADR-037).</summary>
    public static readonly TimeSpan RememberTokenLifetime = TimeSpan.FromDays(30);

    private readonly IAccountStore _accounts;
    private readonly ICharacterStore _characters;
    private readonly IPasswordHasher _hasher;
    private readonly TimeProvider _time;
    private readonly Func<ItemRules> _itemRules;
    private readonly Func<ProgressionConfig> _progression;
    private readonly Func<RaceCatalog> _races;
    private readonly IRememberTokenStore _rememberTokens;
    private readonly ConcurrentDictionary<Guid, LoginFailures> _loginFailures = new();
    private readonly ConcurrentDictionary<string, LoginFailures> _addressFailures = new(StringComparer.Ordinal);
    private readonly Lock _failurePruneGate = new();
    private readonly Lazy<(Bytes32 Hash, byte[] Salt)> _dummyCredentials;

    /// <summary>
    /// Bounds concurrent password hashing so a flood of logins cannot occupy every core; the hashing itself runs on
    /// the thread pool instead of the network I/O thread that called in.
    /// </summary>
    private readonly SemaphoreSlim _hashGate = new(Math.Max(1, Environment.ProcessorCount / 2));

    /// <summary>
    /// Gets extra items granted to new characters. Set only by Debug hosts from <c>CARBON_DEBUG_STARTER_ITEMS</c>
    /// (screenshot review); empty otherwise.
    /// </summary>
    public IReadOnlyList<DebugStarterItem> DebugStarterItems { get; init; } = [];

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
    public AuthService(
        IAccountStore accounts,
        ICharacterStore characters,
        IPasswordHasher hasher,
        TimeProvider? time = null,
        Func<ItemRules>? itemRules = null,
        Func<ProgressionConfig>? progression = null,
        IRememberTokenStore? rememberTokens = null,
        Func<RaceCatalog>? races = null)
    {
        _accounts = accounts ?? throw new ArgumentNullException(nameof(accounts));
        _characters = characters ?? throw new ArgumentNullException(nameof(characters));
        _hasher = hasher ?? throw new ArgumentNullException(nameof(hasher));
        _time = time ?? TimeProvider.System;
        _rememberTokens = rememberTokens ?? NullRememberTokenStore.Instance;
        _dummyCredentials = new Lazy<(Bytes32, byte[])>(this.CreateDummyCredentials);
        if (itemRules is null)
        {
            ItemRules defaults = ItemRules.LoadShippedDefaults();
            itemRules = () => defaults;
        }

        _itemRules = itemRules;
        if (progression is null)
        {
            ProgressionConfig defaults = ProgressionConfig.LoadShippedDefaults();
            progression = () => defaults;
        }

        _progression = progression;
        if (races is null)
        {
            RaceCatalog defaults = RaceCatalog.LoadShippedDefaults();
            races = () => defaults;
        }

        _races = races;
    }

    /// <inheritdoc/>
    public async Task<AuthOutcome> RegisterAsync(string username, string password, ushort protocolVersion, CancellationToken ct = default)
    {
        if (protocolVersion != WireProtocol.Version)
        {
            return new AuthOutcome(AuthStatus.ProtocolMismatch, Guid.Empty);
        }

        if (!IsValidIdentifier(username, 3, 24) || string.IsNullOrEmpty(password) || password.Length < 6 || password.Length > MaxPasswordLength)
        {
            return new AuthOutcome(AuthStatus.InvalidInput, Guid.Empty);
        }

        string trimmed = username.Trim();
        string normalized = trimmed.ToUpperInvariant();
        (Bytes32 hash, byte[] salt) = await this.RunHashAsync(
            () =>
            {
                _hasher.HashPassword(password, out Bytes32 h, out byte[] s);
                return (h, s);
            },
            ct).ConfigureAwait(false);

        AccountRecord account = new(
            Guid.NewGuid(),
            trimmed,
            normalized,
            hash,
            salt,
            _time.GetUtcNow(),
            IsBanned: false);

        bool created = await _accounts.TryCreateAsync(account, ct).ConfigureAwait(false);
        return created
            ? new AuthOutcome(AuthStatus.Ok, account.Id)
            : new AuthOutcome(AuthStatus.AccountExists, Guid.Empty);
    }

    /// <summary>
    /// Authenticates an existing account by username and password without client-address throttling.
    /// </summary>
    public Task<AuthOutcome> LoginAsync(string username, string password, ushort protocolVersion, CancellationToken ct = default) =>
        this.LoginAsync(username, password, protocolVersion, clientAddress: null, ct);

    /// <inheritdoc/>
    public async Task<AuthOutcome> LoginAsync(string username, string password, ushort protocolVersion, string? clientAddress, CancellationToken ct = default)
    {
        if (protocolVersion != WireProtocol.Version)
        {
            return new AuthOutcome(AuthStatus.ProtocolMismatch, Guid.Empty);
        }

        if (string.IsNullOrWhiteSpace(username) || string.IsNullOrEmpty(password) || password.Length > MaxPasswordLength)
        {
            return new AuthOutcome(AuthStatus.InvalidInput, Guid.Empty);
        }

        DateTimeOffset now = _time.GetUtcNow();
        string? address = string.IsNullOrWhiteSpace(clientAddress) ? null : clientAddress;
        if (address is not null && IsLockedOut(_addressFailures, address, MaxFailedLoginsPerAddressWindow, now))
        {
            // Rejected before the lookup and the hash: an address spraying usernames costs the server nothing.
            return new AuthOutcome(AuthStatus.Locked, Guid.Empty);
        }

        string normalized = username.Trim().ToUpperInvariant();
        AccountRecord? existing = await _accounts.FindByUsernameAsync(normalized, ct).ConfigureAwait(false);
        if (existing is null)
        {
            // Verify against a dummy hash so an unknown username takes as long as a wrong password (audit SEC-2).
            _ = await this.RunHashAsync(
                () =>
                {
                    (Bytes32 dummyHash, byte[] dummySalt) = _dummyCredentials.Value;
                    return _hasher.Verify(password, dummyHash, dummySalt);
                },
                ct).ConfigureAwait(false);
            this.RecordAddressFailure(address, now);
            return new AuthOutcome(AuthStatus.InvalidCredentials, Guid.Empty);
        }

        if (existing.IsBanned)
        {
            return new AuthOutcome(AuthStatus.Locked, Guid.Empty);
        }

        if (IsLockedOut(_loginFailures, existing.Id, MaxFailedLoginsPerWindow, now))
        {
            // Rejected before hashing, so brute force against a locked account costs the server nothing.
            return new AuthOutcome(AuthStatus.Locked, Guid.Empty);
        }

        Bytes32 expectedHash = existing.PasswordHash;
        byte[] salt = existing.PasswordSalt;
        bool verified = await this.RunHashAsync(() => _hasher.Verify(password, expectedHash, salt), ct).ConfigureAwait(false);
        if (!verified)
        {
            this.RecordBoundedFailure(_loginFailures, existing.Id, MaxTrackedAccounts, now);
            this.RecordAddressFailure(address, now);
            return new AuthOutcome(AuthStatus.InvalidCredentials, Guid.Empty);
        }

        _ = _loginFailures.TryRemove(existing.Id, out _);
        return new AuthOutcome(AuthStatus.Ok, existing.Id);
    }

    /// <inheritdoc/>
    public async Task<RememberTokenIssue> IssueRememberTokenAsync(Guid accountId, CancellationToken ct = default)
    {
        if (accountId == Guid.Empty)
        {
            throw new ArgumentException("A remember-me token needs a signed-in account.", nameof(accountId));
        }

        Span<byte> random = stackalloc byte[Bytes32.Size];
        RandomNumberGenerator.Fill(random);
        Bytes32 token = new(random);
        CryptographicOperations.ZeroMemory(random);
        DateTimeOffset expires = _time.GetUtcNow() + RememberTokenLifetime;
        await _rememberTokens
            .InsertAsync(new RememberTokenRecord(HashToken(token), accountId, expires), MaxRememberTokensPerAccount, ct)
            .ConfigureAwait(false);
        return new RememberTokenIssue(token, expires);
    }

    /// <inheritdoc/>
    public async Task<AuthOutcome> LoginWithRememberTokenAsync(Bytes32 token, ushort protocolVersion, CancellationToken ct = default)
    {
        if (protocolVersion != WireProtocol.Version)
        {
            return new AuthOutcome(AuthStatus.ProtocolMismatch, Guid.Empty);
        }

        if (token.IsZero)
        {
            return new AuthOutcome(AuthStatus.InvalidCredentials, Guid.Empty);
        }

        Bytes32 hash = HashToken(token);
        RememberTokenRecord? stored = await _rememberTokens.FindAsync(hash, ct).ConfigureAwait(false);
        if (stored is null)
        {
            return new AuthOutcome(AuthStatus.InvalidCredentials, Guid.Empty);
        }

        if (stored.ExpiresAtUtc <= _time.GetUtcNow())
        {
            _ = await _rememberTokens.DeleteAsync(hash, ct).ConfigureAwait(false);
            return new AuthOutcome(AuthStatus.InvalidCredentials, Guid.Empty);
        }

        AccountRecord? account = await _accounts.FindByIdAsync(stored.AccountId, ct).ConfigureAwait(false);
        if (account is null)
        {
            _ = await _rememberTokens.DeleteAsync(hash, ct).ConfigureAwait(false);
            return new AuthOutcome(AuthStatus.InvalidCredentials, Guid.Empty);
        }

        return account.IsBanned
            ? new AuthOutcome(AuthStatus.Locked, Guid.Empty)
            : new AuthOutcome(AuthStatus.Ok, account.Id);
    }

    /// <inheritdoc/>
    public async Task RevokeRememberTokenAsync(Bytes32 token, CancellationToken ct = default)
    {
        if (token.IsZero)
        {
            return;
        }

        _ = await _rememberTokens.DeleteAsync(HashToken(token), ct).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public Task<IReadOnlyList<CharacterRecord>> ListCharactersAsync(Guid accountId, CancellationToken ct = default) =>
        _characters.ListByAccountAsync(accountId, ct);

    private const long DebugForgeKitGold = 50_000L;

    /// <summary>
    /// Gets or sets whether new characters receive the forge review kit (Debug host only, <c>CARBON_DEBUG_FORGE_KIT</c>):
    /// a +8 iron sword in the selected hotbar slot, enhancement materials, protection scrolls and gold.
    /// </summary>
    public bool DebugForgeKit { get; init; }

    /// <summary>
    /// Gets or sets whether the gear the Debug kits grant new characters starts worn to 40 % durability (Debug host only,
    /// <c>CARBON_DEBUG_WORN_GEAR</c>), for review of the blacksmith's repair mode.
    /// </summary>
    public bool DebugWornGear { get; init; }

    /// <summary>
    /// Gets or sets the durability shares (percent of max) the Debug kits' durable items start at, in slot order with the
    /// last repeating (Debug host only, <c>CARBON_DEBUG_WORN_GEAR=p1,p2,...</c>), for review of the ADR-035 warning colours.
    /// </summary>
    public IReadOnlyList<int> DebugWornGearPercents { get; init; } = [];

    /// <summary>Gets the forge level of the worn iron armour new characters start in (Debug host only, <c>CARBON_DEBUG_ARMOR_FX</c>, ADR-055).</summary>
    public byte DebugArmorFxLevel { get; init; }

    /// <summary>Gets the defense enchant lines on each worn armour piece new characters start with (see <see cref="DebugArmorFxLevel"/>).</summary>
    public byte DebugArmorFxLines { get; init; }

    /// <inheritdoc/>
    public async Task<CharacterCreateOutcome> CreateCharacterAsync(
        Guid accountId,
        string characterName,
        CharacterLook look,
        float spawnX,
        float spawnY,
        CancellationToken ct = default)
    {
        if (!IsValidIdentifier(characterName, 2, 20))
        {
            return new CharacterCreateOutcome(false, "invalid_name", null);
        }

        // ADR-042: the server never trusts a look; every id and index must exist in the races.json it runs.
        RaceCatalog races = _races();
        if (races.Check(in look) != CharacterLookStatus.Valid)
        {
            return new CharacterCreateOutcome(false, "invalid_look", null);
        }

        IReadOnlyList<CharacterRecord> existing = await _characters.ListByAccountAsync(accountId, ct).ConfigureAwait(false);
        if (existing.Count >= MaxCharactersPerAccount)
        {
            return new CharacterCreateOutcome(false, "character_limit_reached", null);
        }

        // Every character starts with nothing (ADR-030); only Debug hosts add review items.
        InventoryContainer inv = new(PlayerInventoryLayout.TotalCapacity);
        this.GrantDebugStarterItems(inv);
        const byte selectedSlot = 2;
        if (this.DebugForgeKit)
        {
            GrantForgeKit(_itemRules(), inv, selectedSlot);
        }

        if (this.DebugWornGear)
        {
            WearGear(inv);
        }
        else if (this.DebugWornGearPercents.Count > 0)
        {
            WearGearTo(inv, this.DebugWornGearPercents);
        }

        if (this.DebugArmorFxLevel > 0 || this.DebugArmorFxLines > 0)
        {
            this.WearForgedArmor(inv);
        }

        DerivedCharacterStats stats = CharacterStatCalculator.Compute(
            _itemRules(), _progression(), 1, inv, selectedSlot, progression: null, races.GetStatModifiers(in look));
        byte[] invBlob = InventoryBinaryCodec.Serialize(inv);

        CharacterRecord created = new(
            Guid.NewGuid(),
            accountId,
            characterName.Trim(),
            Level: 1,
            look,
            spawnX,
            spawnY,
            CurrentHealth: stats.MaxHealth,
            MaxHealth: stats.MaxHealth,
            SelectedHotbarSlot: selectedSlot,
            InventoryBlob: invBlob,
            UpdatedAtUtc: _time.GetUtcNow(),
            Experience: 0U,
            CurrentMana: stats.MaxMana,
            MaxMana: stats.MaxMana,
            CurrentStamina: stats.MaxStamina,
            MaxStamina: stats.MaxStamina,
            Class: HeroArchetypeClass.None,
            Flags: CharacterTraits.StarterLoadoutGranted,
            UnlockedSkills: CharacterSkillMask.None,
            ProgressionBlob: [],
            Gold: this.DebugForgeKit ? DebugForgeKitGold : 0L);

        bool inserted = await _characters.TryCreateAsync(created, ct).ConfigureAwait(false);
        return inserted
            ? new CharacterCreateOutcome(true, null, created)
            : new CharacterCreateOutcome(false, "name_taken", null);
    }

    /// <inheritdoc/>
    public async Task<CharacterRecord?> FindOwnedCharacterAsync(Guid accountId, Guid characterId, CancellationToken ct = default)
    {
        CharacterRecord? character = await _characters.FindByIdAsync(characterId, ct).ConfigureAwait(false);
        return character is not null && character.AccountId == accountId ? character : null;
    }

    /// <inheritdoc/>
    public void Dispose() => _hashGate.Dispose();

    private static bool IsLockedOut<TKey>(ConcurrentDictionary<TKey, LoginFailures> failures, TKey key, int limit, DateTimeOffset now)
        where TKey : notnull
    {
        if (!failures.TryGetValue(key, out LoginFailures entry))
        {
            return false;
        }

        if (now - entry.WindowStart >= LoginFailureWindow)
        {
            _ = failures.TryRemove(new KeyValuePair<TKey, LoginFailures>(key, entry));
            return false;
        }

        return entry.Count >= limit;
    }

    private void RecordAddressFailure(string? address, DateTimeOffset now)
    {
        if (address is null)
        {
            return;
        }

        this.RecordBoundedFailure(_addressFailures, address, MaxTrackedAddresses, now);
    }

    private void RecordBoundedFailure<TKey>(ConcurrentDictionary<TKey, LoginFailures> failures, TKey key, int maxTracked, DateTimeOffset now)
        where TKey : notnull
    {
        if (failures.Count >= maxTracked && !failures.ContainsKey(key))
        {
            this.PruneFailures(failures, maxTracked, now);
        }

        _ = failures.AddOrUpdate(
            key,
            static (_, at) => new LoginFailures(1, at),
            static (_, current, at) => at - current.WindowStart >= LoginFailureWindow
                ? new LoginFailures(1, at)
                : current with { Count = current.Count + 1 },
            now);
    }

    private void PruneFailures<TKey>(ConcurrentDictionary<TKey, LoginFailures> failures, int maxTracked, DateTimeOffset now)
        where TKey : notnull
    {
        lock (_failurePruneGate)
        {
            if (failures.Count < maxTracked)
            {
                return;
            }

            foreach (KeyValuePair<TKey, LoginFailures> entry in failures)
            {
                if (now - entry.Value.WindowStart >= LoginFailureWindow)
                {
                    _ = failures.TryRemove(entry);
                }
            }

            int targetCount = maxTracked - Math.Max(1, maxTracked / 16);
            if (failures.Count >= maxTracked)
            {
                foreach (KeyValuePair<TKey, LoginFailures> entry in failures)
                {
                    if (failures.Count <= targetCount)
                    {
                        break;
                    }

                    _ = failures.TryRemove(entry);
                }
            }
        }
    }

    private void WearForgedArmor(InventoryContainer inv)
    {
        ItemRules rules = _itemRules();
        (int Slot, uint ItemId)[] pieces =
        [
            (PlayerInventoryLayout.HeadSlot, StarterGameCatalog.IronHelmet),
            (PlayerInventoryLayout.ChestSlot, StarterGameCatalog.IronChestplate),
            (PlayerInventoryLayout.LegsSlot, StarterGameCatalog.IronLeggings),
            (PlayerInventoryLayout.FeetSlot, StarterGameCatalog.IronBoots),
        ];
        foreach ((int slotIndex, uint itemId) in pieces)
        {
            if (!rules.Items.TryGet(itemId, out ItemArchetype? def))
            {
                continue;
            }

            ItemSlot slot = new(itemId, 1, 0UL, def.MaxDurability);
            if (this.DebugArmorFxLevel > 0)
            {
                slot = ItemEnhancementPolicy.WithUpgradeLevel(in slot, this.DebugArmorFxLevel);
            }

            ItemEnchantments lines = default;
            int added = 0;
            foreach (EnchantDefinition enchant in rules.Enchantments.All)
            {
                if (added >= this.DebugArmorFxLines)
                {
                    break;
                }

                if (enchant.Category == EnchantCategory.Defense && lines.TryAppend(new EnchantLine(enchant.Id, 1), out ItemEnchantments next))
                {
                    lines = next;
                    added++;
                }
            }

            inv.SetSlot(slotIndex, slot with { Enchantments = lines });
        }
    }

    private void GrantDebugStarterItems(InventoryContainer inventory)
    {
        if (this.DebugStarterItems.Count == 0)
        {
            return;
        }

        ItemRules rules = _itemRules();
        foreach (DebugStarterItem extra in this.DebugStarterItems)
        {
            if (!rules.Items.TryGet(extra.ItemId, out ItemArchetype? def))
            {
                continue;
            }

            ItemSlot slot = new(extra.ItemId, extra.Quantity, 0UL, def.MaxDurability);
            if (extra.UpgradeLevel > 0)
            {
                slot = ItemEnhancementPolicy.WithUpgradeLevel(in slot, extra.UpgradeLevel) with
                {
                    Durability = ItemEnhancementPolicy.GetEffectiveMaxDurability(rules, def, extra.UpgradeLevel),
                };
            }

            _ = PlayerInventoryLayout.TryAddBagItem(inventory, in slot, rules.GetMaxStackSize(extra.ItemId));
        }
    }

    private (Bytes32 Hash, byte[] Salt) CreateDummyCredentials()
    {
        _hasher.HashPassword(Guid.NewGuid().ToString("N"), out Bytes32 hash, out byte[] salt);
        return (hash, salt);
    }

    private async Task<T> RunHashAsync<T>(Func<T> work, CancellationToken ct)
    {
        await _hashGate.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            return await Task.Run(work, ct).ConfigureAwait(false);
        }
        finally
        {
            _ = _hashGate.Release();
        }
    }

    /// <summary>SHA-256 of the token: the only form of a remember-me token the server keeps.</summary>
    private static Bytes32 HashToken(Bytes32 token)
    {
        Span<byte> hash = stackalloc byte[Bytes32.Size];
        _ = SHA256.HashData(token.AsSpan(), hash);
        return new Bytes32(hash);
    }

    private static bool IsValidIdentifier(string? value, int minLen, int maxLen)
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

    /// <summary>Failed-login count for one account and when its counting window started.</summary>
    private readonly record struct LoginFailures(int Count, DateTimeOffset WindowStart);

    private static void WearGearTo(InventoryContainer inv, IReadOnlyList<int> percents)
    {
        int next = 0;
        for (int i = 0; i < inv.Capacity; i++)
        {
            ItemSlot slot = inv.GetSlot(i);
            if (!slot.IsEmpty && slot.Durability > 0f)
            {
                int percent = percents[Math.Min(next++, percents.Count - 1)];
                inv.SetSlot(i, slot with { Durability = slot.Durability * percent / 100f });
            }
        }
    }

    private static void WearGear(InventoryContainer inv)
    {
        for (int i = 0; i < inv.Capacity; i++)
        {
            ItemSlot slot = inv.GetSlot(i);
            if (!slot.IsEmpty && slot.Durability > 0f)
            {
                inv.SetSlot(i, slot with { Durability = slot.Durability * 0.4f });
            }
        }
    }

    private static void GrantForgeKit(ItemRules rules, InventoryContainer inv, byte selectedSlot)
    {
        ItemCatalog items = rules.ItemCatalog;
        uint sword = items.ResolveId("iron_sword");
        float durability = rules.Items.TryGet(sword, out ItemArchetype? def) ? ItemEnhancementPolicy.GetEffectiveMaxDurability(rules, def, 8) : 0f;
        inv.SetSlot(selectedSlot, new ItemSlot(sword, 1, Durability: durability, UpgradeLevel: 8));
        foreach ((string code, int quantity) in (ReadOnlySpan<(string, int)>)[("iron_ingot", 40), ("mana_crystal", 60), ("stone_core", 10), ("forge_ward_scroll", 5), ("blessed_forge_scroll", 3)])
        {
            _ = PlayerInventoryLayout.TryAddBagItem(inv, new ItemSlot(items.ResolveId(code), quantity), items.GetMaxStack(items.ResolveId(code)));
        }
    }

    private sealed class NullRememberTokenStore : IRememberTokenStore
    {
        public static readonly NullRememberTokenStore Instance = new();

        public Task InsertAsync(RememberTokenRecord record, int keepPerAccount, CancellationToken ct = default) => Task.CompletedTask;

        public Task<RememberTokenRecord?> FindAsync(Bytes32 tokenHash, CancellationToken ct = default) => Task.FromResult<RememberTokenRecord?>(null);

        public Task<bool> DeleteAsync(Bytes32 tokenHash, CancellationToken ct = default) => Task.FromResult(false);
    }
}

// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Abstractions.Commands;
using Carbon.Abstractions.Identity;
using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.Security;
using Carbon.Abstractions.World;
using Carbon.Application.Identity;
using Carbon.Host.Composition;
using Carbon.Maps.Building.Structures;
using Carbon.Items.Catalog;
using Carbon.Progression.Config;
using Carbon.Progression.Races;
using Carbon.Testing;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace Carbon.Host.Tests;

/// <summary>
/// The account services of a test, wired by the host's own composition: a test names only what it is about.
/// </summary>
internal sealed class TestAccounts : IDisposable
{
    private readonly IAccountStore _accounts;
    private readonly IPasswordHasher _hasher;
    private readonly IRememberTokenStore _rememberTokens;

    public TestAccounts(
        IAccountStore? accounts = null,
        ICharacterStore? characters = null,
        IPasswordHasher? hasher = null,
        TimeProvider? time = null,
        IRememberTokenStore? rememberTokens = null,
        WorldDoor? door = null,
        string? secret = null,
        int maxRegistrationsPerAddress = RegistrationLimits.DefaultPerAddress,
        Func<RaceCatalog>? races = null,
        DebugStarterKit? debugKit = null,
        ILogger? logger = null,
        bool oneLife = false)
    {
        _accounts = accounts ?? Substitute.For<IAccountStore>();
        _hasher = hasher ?? Substitute.For<IPasswordHasher>();
        _rememberTokens = rememberTokens ?? new InMemoryRememberTokenStore();
        this.Door = door ?? WorldDoor.Public();
        this.Time = time ?? new ManualClock();
        this.Attempts = new LoginAttemptGate(new LoginRateLimiter(maxRegistrationsPerAddress), this.Time);
        this.Checker = new PasswordChecker(_hasher, this.HashGate);
        this.Kicked = new KickedAccounts(this.Time);
        ItemRules itemRules = ItemRules.LoadShippedDefaults();
        ProgressionConfig progression = ProgressionConfig.LoadShippedDefaults();
        if (races is null)
        {
            RaceCatalog shipped = RaceCatalog.LoadShippedDefaults();
            races = () => shipped;
        }

        this.Services = AccountServices.Create(
            new AccountStores(_accounts, characters ?? Substitute.For<ICharacterStore>(), _rememberTokens),
            new PasswordTools(_hasher, this.HashGate, this.Checker),
            new SignInRules(this.Attempts, this.Door, secret, this.Doors, this.Kicked, this.Time),
            new NewCharacterContent(() => itemRules, () => progression, races, debugKit ?? DebugStarterKit.None),
            new HouseholdHeroes(_accounts, this.Door, this.Household, oneLife),
            logger ?? NullLogger.Instance);
    }

    public AccountServices Services { get; }

    /// <summary>Gets the owner's heroes (ADR-204).</summary>
    public Household Household { get; } = new();

    public IAccountSignIn SignIn => this.Services.SignIn;

    public IRememberTokens RememberTokens => this.Services.RememberTokens;

    public IAccountRegistration Registration => this.Services.Registration;

    public IAccountCharacters Characters => this.Services.Characters;

    public TimeProvider Time { get; }

    public LoginAttemptGate Attempts { get; }

    public PasswordHashGate HashGate { get; } = new();

    public PasswordChecker Checker { get; }

    public KickedAccounts Kicked { get; }

    public ShutdownDoors Doors { get; } = new();

    /// <summary>Gets the door of the world: a public server's unless the test hands a local one.</summary>
    public WorldDoor Door { get; }

    /// <summary>Password change beside these services, as the host wires it: the same throttle, gate and checker.</summary>
    public PasswordChangeService PasswordChange(IConnectionDisconnectPort disconnect, ILogger? logger = null) =>
        new(_accounts, _hasher, this.Checker, _rememberTokens, this.Attempts, this.HashGate, this.Kicked, disconnect, this.Time,
            logger ?? NullLogger.Instance, this.Door);

    public void Dispose() => this.HashGate.Dispose();
}

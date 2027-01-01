// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Abstractions.Commands;
using Carbon.Abstractions.Identity;
using Carbon.Abstractions.Security;
using Carbon.Abstractions.World.Lifecycle;
using Carbon.Application.Identity.Characters;
using Carbon.Application.Identity.Guests;
using Carbon.Application.Identity.Passwords;
using Carbon.Application.Identity.Security;
using Carbon.Hosting.Composition.Accounts;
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
    private readonly CarbonDatabase? _ownedDatabase;
    private readonly AccountStore _accounts;
    private readonly IPasswordHasher _hasher;
    private readonly RememberTokenStore _rememberTokens;

    public TestAccounts(
        AccountStore? accounts = null,
        CharacterStore? characters = null,
        IPasswordHasher? hasher = null,
        TimeProvider? time = null,
        RememberTokenStore? rememberTokens = null,
        WorldDoor? door = null,
        string? secret = null,
        int maxRegistrationsPerAddress = RegistrationLimits.DefaultPerAddress,
        Func<RaceCatalog>? races = null,
        DebugStarterKit? debugKit = null,
        ILogger? logger = null)
    {
        if (accounts is null || characters is null || rememberTokens is null)
        {
            _ownedDatabase = CarbonDatabase.CreateInMemory();
        }

        _accounts = accounts ?? _ownedDatabase!.Accounts;
        _hasher = hasher ?? Substitute.For<IPasswordHasher>();
        _rememberTokens = rememberTokens ?? _ownedDatabase!.RememberTokens;
        CharacterStore effectiveCharacters = characters ?? _ownedDatabase!.Characters;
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
            new AccountStores(_accounts, effectiveCharacters, _rememberTokens),
            new PasswordServices(_hasher, this.HashGate, this.Checker),
            new SignInRules(this.Attempts, this.Door, secret, this.Doors, this.Kicked, this.Time),
            new NewCharacterContent(() => itemRules, () => progression, races, debugKit ?? DebugStarterKit.None),
            logger ?? NullLogger.Instance);
    }

    public AccountServices Services { get; }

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

    public void Dispose()
    {
        this.HashGate.Dispose();
        _ownedDatabase?.Dispose();
    }
}

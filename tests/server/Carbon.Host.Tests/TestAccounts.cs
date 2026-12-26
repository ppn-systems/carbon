// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Abstractions.Identity;
using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.Security;
using Carbon.Abstractions.World;
using Carbon.Application.Identity;
using Carbon.Progression.Races;
using Carbon.Testing;
using Microsoft.Extensions.Logging;
using NSubstitute;

namespace Carbon.Host.Tests;

/// <summary>
/// The account services of a test, wired the one way the host wires them: a test names only what it is about.
/// </summary>
internal sealed class TestAccounts : IDisposable
{
    private readonly AuthService _auth;

    public TestAccounts(
        IAccountStore? accounts = null,
        ICharacterStore? characters = null,
        IPasswordHasher? hasher = null,
        TimeProvider? time = null,
        IRememberTokenStore? rememberTokens = null,
        SingleplayerAuthOptions? singleplayer = null,
        int maxRegistrationsPerAddress = RegistrationLimits.DefaultPerAddress,
        Func<RaceCatalog>? races = null,
        DebugStarterKit? debugKit = null,
        ILogger? logger = null)
    {
        this.Time = time ?? new ManualClock();
        this.Attempts = new LoginAttemptGate(new LoginRateLimiter(maxRegistrationsPerAddress), this.Time);
        _auth = new AuthService(
            accounts ?? Substitute.For<IAccountStore>(),
            characters ?? Substitute.For<ICharacterStore>(),
            hasher ?? Substitute.For<IPasswordHasher>(),
            this.Time,
            rememberTokens: rememberTokens ?? new InMemoryRememberTokenStore(),
            races: races,
            singleplayer: singleplayer,
            attempts: this.Attempts,
            hashGate: this.HashGate,
            logger: logger)
        {
            DebugKit = debugKit ?? DebugStarterKit.None,
        };
    }

    public TimeProvider Time { get; }

    public LoginAttemptGate Attempts { get; }

    public PasswordHashGate HashGate { get; } = new();

    public IAuthService SignIn => _auth;

    public IAuthService Registration => _auth;

    public IAuthService Characters => _auth;

    public KickedAccounts Kicked => _auth.Kicked;

    public ShutdownDoors Doors => _auth.Doors;

    public void Dispose()
    {
        _auth.Dispose();
        this.HashGate.Dispose();
    }
}

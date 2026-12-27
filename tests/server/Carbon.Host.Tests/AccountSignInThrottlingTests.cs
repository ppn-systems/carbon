// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Identity;
using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.Security;
using Carbon.Application.Identity;
using Carbon.Contracts.Common.Wire;
using Carbon.Contracts.Identity.Passwords;
using Carbon.Contracts.Identity.SignIn;
using Carbon.Testing;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Carbon.Host.Tests;

public sealed class AccountSignInThrottlingTests
{
    private const string Username = "hero";
    private const string Password = "correct-horse";

    [Fact]
    public async Task LoginAsync_AfterMaxFailedAttempts_LocksAccountWithoutHashing()
    {
        Harness h = new();
        using TestAccounts auth = h.CreateService();

        for (int i = 0; i < LoginRateLimiter.MaxFailedLoginsPerWindow; i++)
        {
            (await auth.SignIn.LoginAsync(Username, "wrong", WireProtocol.Version, clientAddress: null).ConfigureAwait(true)).Status
                .Should().Be(AuthStatus.InvalidCredentials);
        }

        AuthOutcome locked = await auth.SignIn.LoginAsync(Username, Password, WireProtocol.Version, clientAddress: null).ConfigureAwait(true);

        locked.Status.Should().Be(AuthStatus.Locked, "even the correct password is refused while the account is locked");
        h.Hasher.VerifyCalls.Should().Be(LoginRateLimiter.MaxFailedLoginsPerWindow, "a locked account is rejected before hashing");
    }

    [Fact]
    public async Task LoginAsync_AfterLockoutWindowElapses_AcceptsCorrectPassword()
    {
        Harness h = new();
        using TestAccounts auth = h.CreateService();
        for (int i = 0; i < LoginRateLimiter.MaxFailedLoginsPerWindow; i++)
        {
            _ = await auth.SignIn.LoginAsync(Username, "wrong", WireProtocol.Version, clientAddress: null).ConfigureAwait(true);
        }

        h.Time.Advance(LoginRateLimiter.LoginFailureWindow);

        (await auth.SignIn.LoginAsync(Username, Password, WireProtocol.Version, clientAddress: null).ConfigureAwait(true)).Status
            .Should().Be(AuthStatus.Ok);
    }

    [Fact]
    public async Task LoginAsync_SuccessfulLogin_ResetsFailureCount()
    {
        Harness h = new();
        using TestAccounts auth = h.CreateService();
        for (int i = 0; i < LoginRateLimiter.MaxFailedLoginsPerWindow - 1; i++)
        {
            _ = await auth.SignIn.LoginAsync(Username, "wrong", WireProtocol.Version, clientAddress: null).ConfigureAwait(true);
        }

        (await auth.SignIn.LoginAsync(Username, Password, WireProtocol.Version, clientAddress: null).ConfigureAwait(true)).Status.Should().Be(AuthStatus.Ok);
        (await auth.SignIn.LoginAsync(Username, "wrong", WireProtocol.Version, clientAddress: null).ConfigureAwait(true)).Status
            .Should().Be(AuthStatus.InvalidCredentials, "the earlier failures were cleared by the successful login");
    }

    [Fact]
    public async Task LoginAsync_PasswordLongerThanCap_ReturnsInvalidInputWithoutHashing()
    {
        Harness h = new();
        using TestAccounts auth = h.CreateService();

        AuthOutcome outcome = await auth
            .SignIn.LoginAsync(Username, new string('x', PasswordRules.MaxLength + 1), WireProtocol.Version, clientAddress: null)
            .ConfigureAwait(true);

        outcome.Status.Should().Be(AuthStatus.InvalidInput);
        h.Hasher.VerifyCalls.Should().Be(0);
    }

    [Fact]
    public async Task LoginAsync_UnknownUsername_StillVerifiesAgainstDummyHash()
    {
        Harness h = new();
        using TestAccounts auth = h.CreateService();

        AuthOutcome outcome = await auth.SignIn.LoginAsync("nobody", Password, WireProtocol.Version, clientAddress: null).ConfigureAwait(true);

        outcome.Status.Should().Be(AuthStatus.InvalidCredentials);
        h.Hasher.VerifyCalls.Should().Be(1, "an unknown username must cost as much as a wrong password (audit SEC-2)");
    }

    [Fact]
    public async Task LoginAsync_ManyFailuresFromOneAddress_LocksThatAddressOnly()
    {
        Harness h = new();
        using TestAccounts auth = h.CreateService();
        const string attacker = "203.0.113.7";

        for (int i = 0; i < LoginRateLimiter.MaxFailedLoginsPerAddressWindow; i++)
        {
            (await auth.SignIn.LoginAsync($"user{i}", "wrong", WireProtocol.Version, attacker).ConfigureAwait(true)).Status
                .Should().Be(AuthStatus.InvalidCredentials);
        }

        int verifiesBefore = h.Hasher.VerifyCalls;
        (await auth.SignIn.LoginAsync(Username, Password, WireProtocol.Version, attacker).ConfigureAwait(true)).Status
            .Should().Be(AuthStatus.Locked, "the address sprayed usernames past the per-address limit");
        h.Hasher.VerifyCalls.Should().Be(verifiesBefore, "a locked address is rejected before hashing");

        (await auth.SignIn.LoginAsync(Username, Password, WireProtocol.Version, "198.51.100.2").ConfigureAwait(true)).Status
            .Should().Be(AuthStatus.Ok, "other addresses are unaffected");
    }

    [Fact]
    public async Task LoginAsync_LockedAddressAfterWindowElapses_IsAcceptedAgain()
    {
        Harness h = new();
        using TestAccounts auth = h.CreateService();
        const string address = "203.0.113.8";
        for (int i = 0; i < LoginRateLimiter.MaxFailedLoginsPerAddressWindow; i++)
        {
            _ = await auth.SignIn.LoginAsync($"user{i}", "wrong", WireProtocol.Version, address).ConfigureAwait(true);
        }

        h.Time.Advance(LoginRateLimiter.LoginFailureWindow);

        (await auth.SignIn.LoginAsync(Username, Password, WireProtocol.Version, address).ConfigureAwait(true)).Status
            .Should().Be(AuthStatus.Ok);
    }

    [Fact]
    public async Task LoginAsync_AccountFailuresAfterWindowElapses_AreClearedAndAllowFreshWindow()
    {
        Harness h = new();
        using TestAccounts auth = h.CreateService();

        for (int i = 0; i < LoginRateLimiter.MaxFailedLoginsPerWindow - 1; i++)
        {
            (await auth.SignIn.LoginAsync(Username, "wrong", WireProtocol.Version, clientAddress: null).ConfigureAwait(true)).Status
                .Should().Be(AuthStatus.InvalidCredentials);
        }

        h.Time.Advance(LoginRateLimiter.LoginFailureWindow);

        for (int i = 0; i < LoginRateLimiter.MaxFailedLoginsPerWindow; i++)
        {
            (await auth.SignIn.LoginAsync(Username, "wrong", WireProtocol.Version, clientAddress: null).ConfigureAwait(true)).Status
                .Should().Be(AuthStatus.InvalidCredentials, "the expired account failure window was pruned");
        }

        (await auth.SignIn.LoginAsync(Username, Password, WireProtocol.Version, clientAddress: null).ConfigureAwait(true)).Status
            .Should().Be(AuthStatus.Locked);
    }

    [Fact]
    public async Task LoginAsync_FailuresFromOneAddress_LeaveTheAccountOpenToOthers()
    {
        Harness h = new();
        using TestAccounts auth = h.CreateService();
        const string attacker = "203.0.113.9";
        for (int i = 0; i < LoginRateLimiter.MaxFailedLoginsPerWindow; i++)
        {
            _ = await auth.SignIn.LoginAsync(Username, "wrong", WireProtocol.Version, attacker).ConfigureAwait(true);
        }

        (await auth.SignIn.LoginAsync(Username, Password, WireProtocol.Version, attacker).ConfigureAwait(true)).Status
            .Should().Be(AuthStatus.Locked, "the guessing address is refused for this account");
        (await auth.SignIn.LoginAsync(Username, Password, WireProtocol.Version, "198.51.100.3").ConfigureAwait(true)).Status
            .Should().Be(AuthStatus.Ok, "knowing a name must not lock its owner out");
    }

    [Fact]
    public async Task LoginAsync_FailuresFromManyAddresses_LockTheAccountAtTheCeiling()
    {
        Harness h = new();
        using TestAccounts auth = h.CreateService();
        for (int i = 0; i < LoginRateLimiter.MaxFailedLoginsPerAccountWindow; i++)
        {
            string address = $"198.51.100.{i / LoginRateLimiter.MaxFailedLoginsPerWindow}";
            (await auth.SignIn.LoginAsync(Username, "wrong", WireProtocol.Version, address).ConfigureAwait(true)).Status
                .Should().Be(AuthStatus.InvalidCredentials);
        }

        (await auth.SignIn.LoginAsync(Username, Password, WireProtocol.Version, "203.0.113.200").ConfigureAwait(true)).Status
            .Should().Be(AuthStatus.Locked);
        h.Hasher.VerifyCalls.Should().Be(LoginRateLimiter.MaxFailedLoginsPerAccountWindow);
    }

    [Fact]
    public async Task RegisterAsync_PastTheAddressBudget_IsRefusedWithoutHashingUntilTheWindowEnds()
    {
        Harness h = new();
        using TestAccounts auth = h.CreateService();
        const string address = "203.0.113.10";
        for (int i = 0; i < RegistrationLimits.DefaultPerAddress; i++)
        {
            (await auth.Registration.RegisterAsync($"newcomer{i}", Password, WireProtocol.Version, address).ConfigureAwait(true)).Status
                .Should().Be(AuthStatus.Ok);
        }

        (await auth.Registration.RegisterAsync("one_more", Password, WireProtocol.Version, address).ConfigureAwait(true)).Status
            .Should().Be(AuthStatus.Locked);
        h.Hasher.HashCalls.Should().Be(RegistrationLimits.DefaultPerAddress);
        (await auth.Registration.RegisterAsync("elsewhere", Password, WireProtocol.Version, "198.51.100.4").ConfigureAwait(true)).Status
            .Should().Be(AuthStatus.Ok, "other addresses keep their own budget");

        h.Time.Advance(LoginRateLimiter.RegistrationWindow);

        (await auth.Registration.RegisterAsync("one_more", Password, WireProtocol.Version, address).ConfigureAwait(true)).Status
            .Should().Be(AuthStatus.Ok);
    }

    [Theory]
    [InlineData(2, 2)]
    [InlineData(0, 8)]
    public async Task RegisterAsync_ConfiguredLimit_ReplacesTheDefaultAndZeroSetsNone(int limit, int accepted)
    {
        Harness h = new();
        using TestAccounts auth = h.CreateService(limit);
        const string address = "203.0.113.10";

        int ok = 0;
        for (int i = 0; i < 8; i++)
        {
            AuthOutcome outcome = await auth.Registration.RegisterAsync($"newcomer{i}", Password, WireProtocol.Version, address).ConfigureAwait(true);
            ok += outcome.Status == AuthStatus.Ok ? 1 : 0;
        }

        ok.Should().Be(accepted);
    }

    [Fact]
    public async Task RegisterAsync_TakenName_IsAnsweredWithoutHashing()
    {
        Harness h = new();
        using TestAccounts auth = h.CreateService();

        AuthOutcome outcome = await auth.Registration.RegisterAsync(Username, Password, WireProtocol.Version, "203.0.113.11").ConfigureAwait(true);

        outcome.Status.Should().Be(AuthStatus.AccountExists);
        h.Hasher.HashCalls.Should().Be(0);
    }

    private sealed class Harness
    {
        public Harness()
        {
            AccountRecord account = new(
                Guid.NewGuid(),
                Username,
                Username.ToUpperInvariant(),
                new PasswordVerifier(string.Empty),
                this.Time.GetUtcNow(),
                IsBanned: false);
            this.Accounts.FindByUsernameAsync(Username.ToUpperInvariant(), Arg.Any<CancellationToken>())
                .Returns(Task.FromResult<AccountRecord?>(account));
            this.Accounts.FindStoredByIdAsync(account.Id, Arg.Any<CancellationToken>()).Returns(Task.FromResult<AccountRecord?>(account));
            this.Accounts.TryCreateAsync(Arg.Any<AccountRecord>(), Arg.Any<CancellationToken>()).ReturnsForAnyArgs(Task.FromResult(true));
        }

        public IAccountStore Accounts { get; } = Substitute.For<IAccountStore>();

        public CountingHasher Hasher { get; } = new();

        public ManualClock Time { get; } = new(new DateTimeOffset(2026, 11, 26, 12, 0, 0, TimeSpan.Zero));

        public TestAccounts CreateService(int maxRegistrationsPerAddress = RegistrationLimits.DefaultPerAddress) =>
            new(this.Accounts, Substitute.For<ICharacterStore>(), this.Hasher, this.Time, maxRegistrationsPerAddress: maxRegistrationsPerAddress);
    }

    /// <summary>Accepts only <see cref="Password"/> and counts verifications.</summary>
    private sealed class CountingHasher : IPasswordHasher
    {
        private int _verifyCalls;
        private int _hashCalls;

        public int HashCalls => Volatile.Read(ref _hashCalls);

        public int VerifyCalls => Volatile.Read(ref _verifyCalls);

        public PasswordVerifier Hash(string password)
        {
            _ = Interlocked.Increment(ref _hashCalls);
            return new PasswordVerifier(string.Empty);
        }

        public PasswordCheck Verify(string password, PasswordVerifier verifier)
        {
            _ = Interlocked.Increment(ref _verifyCalls);
            return password == Password ? PasswordCheck.Right : PasswordCheck.Wrong;
        }
    }
}

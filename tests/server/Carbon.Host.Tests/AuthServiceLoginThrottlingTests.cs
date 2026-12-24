// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Identity;
using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.Security;
using Carbon.Application.Identity;
using Carbon.Contracts.Common;
using Carbon.Contracts.Identity;
using FluentAssertions;
using NSubstitute;
using Nalix.Abstractions.Primitives;
using Xunit;

namespace Carbon.Host.Tests;

public sealed class AuthServiceLoginThrottlingTests
{
    private const string Username = "hero";
    private const string Password = "correct-horse";

    [Fact]
    public async Task LoginAsync_AfterMaxFailedAttempts_LocksAccountWithoutHashing()
    {
        Harness h = new();
        using AuthService auth = h.CreateService();

        for (int i = 0; i < LoginRateLimiter.MaxFailedLoginsPerWindow; i++)
        {
            (await auth.LoginAsync(Username, "wrong", WireProtocol.Version, clientAddress: null).ConfigureAwait(true)).Status
                .Should().Be(AuthStatus.InvalidCredentials);
        }

        AuthOutcome locked = await auth.LoginAsync(Username, Password, WireProtocol.Version, clientAddress: null).ConfigureAwait(true);

        locked.Status.Should().Be(AuthStatus.Locked, "even the correct password is refused while the account is locked");
        h.Hasher.VerifyCalls.Should().Be(LoginRateLimiter.MaxFailedLoginsPerWindow, "a locked account is rejected before hashing");
    }

    [Fact]
    public async Task LoginAsync_AfterLockoutWindowElapses_AcceptsCorrectPassword()
    {
        Harness h = new();
        using AuthService auth = h.CreateService();
        for (int i = 0; i < LoginRateLimiter.MaxFailedLoginsPerWindow; i++)
        {
            _ = await auth.LoginAsync(Username, "wrong", WireProtocol.Version, clientAddress: null).ConfigureAwait(true);
        }

        h.Time.Advance(LoginRateLimiter.LoginFailureWindow);

        (await auth.LoginAsync(Username, Password, WireProtocol.Version, clientAddress: null).ConfigureAwait(true)).Status
            .Should().Be(AuthStatus.Ok);
    }

    [Fact]
    public async Task LoginAsync_SuccessfulLogin_ResetsFailureCount()
    {
        Harness h = new();
        using AuthService auth = h.CreateService();
        for (int i = 0; i < LoginRateLimiter.MaxFailedLoginsPerWindow - 1; i++)
        {
            _ = await auth.LoginAsync(Username, "wrong", WireProtocol.Version, clientAddress: null).ConfigureAwait(true);
        }

        (await auth.LoginAsync(Username, Password, WireProtocol.Version, clientAddress: null).ConfigureAwait(true)).Status.Should().Be(AuthStatus.Ok);
        (await auth.LoginAsync(Username, "wrong", WireProtocol.Version, clientAddress: null).ConfigureAwait(true)).Status
            .Should().Be(AuthStatus.InvalidCredentials, "the earlier failures were cleared by the successful login");
    }

    [Fact]
    public async Task LoginAsync_PasswordLongerThanCap_ReturnsInvalidInputWithoutHashing()
    {
        Harness h = new();
        using AuthService auth = h.CreateService();

        AuthOutcome outcome = await auth
            .LoginAsync(Username, new string('x', AuthService.MaxPasswordLength + 1), WireProtocol.Version, clientAddress: null)
            .ConfigureAwait(true);

        outcome.Status.Should().Be(AuthStatus.InvalidInput);
        h.Hasher.VerifyCalls.Should().Be(0);
    }

    [Fact]
    public async Task LoginAsync_UnknownUsername_StillVerifiesAgainstDummyHash()
    {
        Harness h = new();
        using AuthService auth = h.CreateService();

        AuthOutcome outcome = await auth.LoginAsync("nobody", Password, WireProtocol.Version, clientAddress: null).ConfigureAwait(true);

        outcome.Status.Should().Be(AuthStatus.InvalidCredentials);
        h.Hasher.VerifyCalls.Should().Be(1, "an unknown username must cost as much as a wrong password (audit SEC-2)");
    }

    [Fact]
    public async Task LoginAsync_ManyFailuresFromOneAddress_LocksThatAddressOnly()
    {
        Harness h = new();
        using AuthService auth = h.CreateService();
        const string attacker = "203.0.113.7";

        for (int i = 0; i < LoginRateLimiter.MaxFailedLoginsPerAddressWindow; i++)
        {
            (await auth.LoginAsync($"user{i}", "wrong", WireProtocol.Version, attacker).ConfigureAwait(true)).Status
                .Should().Be(AuthStatus.InvalidCredentials);
        }

        int verifiesBefore = h.Hasher.VerifyCalls;
        (await auth.LoginAsync(Username, Password, WireProtocol.Version, attacker).ConfigureAwait(true)).Status
            .Should().Be(AuthStatus.Locked, "the address sprayed usernames past the per-address limit");
        h.Hasher.VerifyCalls.Should().Be(verifiesBefore, "a locked address is rejected before hashing");

        (await auth.LoginAsync(Username, Password, WireProtocol.Version, "198.51.100.2").ConfigureAwait(true)).Status
            .Should().Be(AuthStatus.Ok, "other addresses are unaffected");
    }

    [Fact]
    public async Task LoginAsync_LockedAddressAfterWindowElapses_IsAcceptedAgain()
    {
        Harness h = new();
        using AuthService auth = h.CreateService();
        const string address = "203.0.113.8";
        for (int i = 0; i < LoginRateLimiter.MaxFailedLoginsPerAddressWindow; i++)
        {
            _ = await auth.LoginAsync($"user{i}", "wrong", WireProtocol.Version, address).ConfigureAwait(true);
        }

        h.Time.Advance(LoginRateLimiter.LoginFailureWindow);

        (await auth.LoginAsync(Username, Password, WireProtocol.Version, address).ConfigureAwait(true)).Status
            .Should().Be(AuthStatus.Ok);
    }

    [Fact]
    public async Task LoginAsync_AccountFailuresAfterWindowElapses_AreClearedAndAllowFreshWindow()
    {
        Harness h = new();
        using AuthService auth = h.CreateService();

        for (int i = 0; i < LoginRateLimiter.MaxFailedLoginsPerWindow - 1; i++)
        {
            (await auth.LoginAsync(Username, "wrong", WireProtocol.Version, clientAddress: null).ConfigureAwait(true)).Status
                .Should().Be(AuthStatus.InvalidCredentials);
        }

        h.Time.Advance(LoginRateLimiter.LoginFailureWindow);

        for (int i = 0; i < LoginRateLimiter.MaxFailedLoginsPerWindow; i++)
        {
            (await auth.LoginAsync(Username, "wrong", WireProtocol.Version, clientAddress: null).ConfigureAwait(true)).Status
                .Should().Be(AuthStatus.InvalidCredentials, "the expired account failure window was pruned");
        }

        (await auth.LoginAsync(Username, Password, WireProtocol.Version, clientAddress: null).ConfigureAwait(true)).Status
            .Should().Be(AuthStatus.Locked);
    }

    private sealed class Harness
    {
        public Harness()
        {
            AccountRecord account = new(
                Guid.NewGuid(),
                Username,
                Username.ToUpperInvariant(),
                Bytes32.Zero,
                [2],
                this.Time.GetUtcNow(),
                IsBanned: false);
            this.Accounts.FindByUsernameAsync(Username.ToUpperInvariant(), Arg.Any<CancellationToken>())
                .Returns(Task.FromResult<AccountRecord?>(account));
        }

        public IAccountStore Accounts { get; } = Substitute.For<IAccountStore>();

        public CountingHasher Hasher { get; } = new();

        public ManualTimeProvider Time { get; } = new(new DateTimeOffset(2026, 11, 26, 12, 0, 0, TimeSpan.Zero));

        public AuthService CreateService() => new(this.Accounts, Substitute.For<ICharacterStore>(), this.Hasher, this.Time);
    }

    /// <summary>Accepts only <see cref="Password"/> and counts verifications.</summary>
    private sealed class CountingHasher : IPasswordHasher
    {
        private int _verifyCalls;

        public int VerifyCalls => Volatile.Read(ref _verifyCalls);

        public void HashPassword(string password, out Bytes32 hash, out byte[] salt)
        {
            hash = Bytes32.Zero;
            salt = [2];
        }

        public bool Verify(string password, in Bytes32 expectedHash, ReadOnlySpan<byte> salt)
        {
            _ = Interlocked.Increment(ref _verifyCalls);
            return password == Password;
        }
    }

    private sealed class ManualTimeProvider(DateTimeOffset start) : TimeProvider
    {
        private DateTimeOffset _now = start;

        public override DateTimeOffset GetUtcNow() => _now;

        public void Advance(TimeSpan by) => _now += by;
    }
}

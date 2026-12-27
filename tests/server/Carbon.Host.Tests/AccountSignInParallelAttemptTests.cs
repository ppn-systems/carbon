// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Identity;
using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.Security;
using Carbon.Application.Identity;
using Carbon.Contracts.Common.Wire;
using Carbon.Contracts.Identity.SignIn;
using Carbon.Testing;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>
/// Many connections of one address may ask at once, because request limits are per connection; what protects an account
/// stays per address.
/// </summary>
public sealed class AccountSignInParallelAttemptTests
{
    private const string Address = "203.0.113.20";

    [Theory]
    [InlineData(1, LoginRateLimiter.MaxFailedLoginsPerWindow)]
    [InlineData(40, LoginRateLimiter.MaxFailedLoginsPerAddressWindow)]
    public async Task LoginAsync_WrongPasswordsSentAtOnce_AreVerifiedNoMoreOftenThanOneByOne(int accounts, int allowed)
    {
        SlowHasher hasher = new();
        using TestAccounts auth = CreateService(hasher);

        AuthOutcome[] outcomes = await Task.WhenAll(Enumerable.Range(0, 40)
            .Select(i => auth.SignIn.LoginAsync($"hero{i % accounts}", "wrong", WireProtocol.Version, Address))).ConfigureAwait(true);

        hasher.VerifyCalls.Should().Be(allowed);
        outcomes.Count(o => o.Status == AuthStatus.InvalidCredentials).Should().Be(allowed);
        outcomes.Count(o => o.Status == AuthStatus.Locked).Should().Be(40 - allowed);
    }

    [Fact]
    public async Task LoginAsync_ManyCorrectPasswordsSentAtOnce_AllSignIn()
    {
        using TestAccounts auth = CreateService(new SlowHasher());

        AuthOutcome[] outcomes = await Task.WhenAll(Enumerable.Range(0, 40)
            .Select(i => auth.SignIn.LoginAsync($"hero{i}", SlowHasher.Password, WireProtocol.Version, Address))).ConfigureAwait(true);

        outcomes.Should().OnlyContain(o => o.Status == AuthStatus.Ok);
    }

    [Fact]
    public async Task LoginAsync_WhileTheHashRuns_DoesNotHoldTheCallingThread()
    {
        using ManualResetEventSlim release = new();
        using TestAccounts auth = CreateService(new SlowHasher(release));

        Task<AuthOutcome> login = auth.SignIn.LoginAsync("hero0", SlowHasher.Password, WireProtocol.Version, Address);

        login.IsCompleted.Should().BeFalse("the handler's thread came back while the hash is still running");
        release.Set();
        (await Eventually.CompletesAsync(login, "the sign-in is answered").ConfigureAwait(true)).Status.Should().Be(AuthStatus.Ok);
    }

    private static TestAccounts CreateService(IPasswordHasher hasher)
    {
        IAccountStore accounts = Substitute.For<IAccountStore>();
        Dictionary<Guid, AccountRecord> found = [];
        _ = accounts.FindByUsernameAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(call =>
        {
            string name = call.Arg<string>();
            Guid id = new(int.Parse(name.AsSpan(4), System.Globalization.CultureInfo.InvariantCulture) + 1, 0, 0, new byte[8]);
            AccountRecord account = new(id, name, name, new PasswordVerifier(string.Empty), default, IsBanned: false);
            lock (found)
            {
                found[id] = account;
            }

            return Task.FromResult<AccountRecord?>(account);
        });
        _ = accounts.FindStoredByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(call =>
        {
            lock (found)
            {
                return Task.FromResult(found.GetValueOrDefault(call.Arg<Guid>()));
            }
        });
        return new TestAccounts(accounts, Substitute.For<ICharacterStore>(), hasher);
    }

    /// <summary>Takes long enough that requests sent at once are all in flight together.</summary>
    private sealed class SlowHasher(ManualResetEventSlim? release = null) : IPasswordHasher
    {
        public const string Password = "correct-horse";

        private int _verifyCalls;

        public int VerifyCalls => Volatile.Read(ref _verifyCalls);

        public PasswordVerifier Hash(string password) => new(string.Empty);

        public PasswordCheck Verify(string password, PasswordVerifier verifier)
        {
            _ = Interlocked.Increment(ref _verifyCalls);
            if (release is null)
            {
                Thread.Sleep(5);
            }
            else
            {
                release.Wait(TimeSpan.FromSeconds(30));
            }

            return password == Password ? PasswordCheck.Right : PasswordCheck.Wrong;
        }
    }
}

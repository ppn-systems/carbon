// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Identity;
using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.Security;
using Carbon.Application.Identity;
using Carbon.Contracts.Common.Wire;
using Carbon.Contracts.Identity.Passwords;
using Carbon.Contracts.Identity.SignIn;
using Carbon.Host.Tests.Fakes;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>
/// What a sign-in answers and what it costs: the answer and the hashes made (to hash, to verify) for every way a
/// sign-in can go.
/// </summary>
public sealed class SignInAnswerTableTests
{
    private const string Name = "hero";
    private const string Right = "correct-horse";
    private const string Address = "198.51.100.7";
    private const string Secret = "0123456789ABCDEF0123456789ABCDEF0123456789ABCDEF0123456789ABCDEF";

    [Theory]
    [InlineData("right password", AuthStatus.Ok, 0, 1)]
    [InlineData("unknown name", AuthStatus.InvalidCredentials, 1, 1)]
    [InlineData("unknown name again", AuthStatus.InvalidCredentials, 0, 1)]
    [InlineData("wrong password", AuthStatus.InvalidCredentials, 0, 1)]
    [InlineData("banned, right password", AuthStatus.Locked, 0, 0)]
    [InlineData("banned, wrong password", AuthStatus.Locked, 0, 0)]
    [InlineData("banned after the account was read", AuthStatus.Locked, 0, 1)]
    [InlineData("kicked, right password", AuthStatus.Locked, 0, 1)]
    [InlineData("kicked, wrong password", AuthStatus.InvalidCredentials, 0, 1)]
    [InlineData("address locked", AuthStatus.Locked, 0, 0)]
    [InlineData("account locked to the address", AuthStatus.Locked, 0, 0)]
    [InlineData("server closing", AuthStatus.ServerClosing, 0, 0)]
    [InlineData("another protocol", AuthStatus.ProtocolMismatch, 0, 0)]
    [InlineData("another protocol, server closing", AuthStatus.ProtocolMismatch, 0, 0)]
    [InlineData("no password", AuthStatus.InvalidInput, 0, 0)]
    [InlineData("password too long", AuthStatus.InvalidInput, 0, 0)]
    public async Task SignIn_AnswersAndCostsAsTheTableSays(string row, AuthStatus answer, int hashes, int verifications)
    {
        AccountStoreOfOne accounts = new();
        CountingHasher hasher = new();
        using TestAccounts services = new(accounts, hasher: hasher);
        (string name, string password, ushort version) = (Name, Right, WireProtocol.Version);
        switch (row)
        {
            case "unknown name":
                name = "nobody";
                break;
            case "unknown name again":
                name = "nobody";
                _ = await services.SignIn.LoginAsync(name, password, version, Address).ConfigureAwait(true);
                break;
            case "wrong password":
                password = "wrong";
                break;
            case "banned, right password":
                accounts.Account = accounts.Account with { IsBanned = true };
                break;
            case "banned, wrong password":
                accounts.Account = accounts.Account with { IsBanned = true };
                password = "wrong";
                break;
            case "banned after the account was read":
                accounts.Stored = account => account with { IsBanned = true };
                break;
            case "kicked, right password":
                services.Kicked.Mark(accounts.Account.Id);
                break;
            case "kicked, wrong password":
                services.Kicked.Mark(accounts.Account.Id);
                password = "wrong";
                break;
            case "address locked":
                for (int i = 0; i < LoginRateLimiter.MaxFailedLoginsPerAddressWindow; i++)
                {
                    services.Attempts.Limiter.RecordAddressFailure(Address, services.Time.GetUtcNow());
                }

                break;
            case "account locked to the address":
                for (int i = 0; i < LoginRateLimiter.MaxFailedLoginsPerWindow; i++)
                {
                    services.Attempts.Limiter.RecordAccountFailure(accounts.Account.Id, Address, services.Time.GetUtcNow());
                }

                break;
            case "server closing":
                services.Doors.IsClosed = true;
                break;
            case "another protocol":
                version++;
                break;
            case "another protocol, server closing":
                version++;
                services.Doors.IsClosed = true;
                break;
            case "no password":
                password = string.Empty;
                break;
            case "password too long":
                password = new string('p', PasswordRules.MaxLength + 1);
                break;
            default:
                row.Should().Be("right password");
                break;
        }

        (int hashed, int verified) = (hasher.Hashes, hasher.Verifications);
        AuthOutcome outcome = await services.SignIn.LoginAsync(name, password, version, Address).ConfigureAwait(true);

        outcome.Status.Should().Be(answer);
        outcome.AccountId.Should().Be(answer == AuthStatus.Ok ? accounts.Account.Id : Guid.Empty);
        (hasher.Hashes - hashed).Should().Be(hashes);
        (hasher.Verifications - verified).Should().Be(verifications);
    }

    [Theory]
    [InlineData("nobody")]
    [InlineData(Name)]
    public async Task SignIn_EveryHashSlotTaken_WaitsAndThenAnswers(string name)
    {
        AccountStoreOfOne accounts = new();
        CountingHasher hasher = new();
        using TestAccounts services = new(accounts, hasher: hasher);
        using ManualResetEventSlim release = new();
        List<Task<bool>> holders = [];
        for (int i = 0; i < Math.Max(1, Environment.ProcessorCount / 2); i++)
        {
            holders.Add(services.HashGate.RunAsync(() => release.Wait(TimeSpan.FromSeconds(30)), CancellationToken.None));
        }

        Task<AuthOutcome> login = services.SignIn.LoginAsync(name, "wrong", WireProtocol.Version, Address);

        login.IsCompleted.Should().BeFalse("it waits for a slot; it is not refused");
        hasher.Verifications.Should().Be(0, "nothing is hashed outside the gate");
        release.Set();
        (await Eventually.CompletesAsync(login, "the sign-in is answered").ConfigureAwait(true)).Status.Should().Be(AuthStatus.InvalidCredentials);
        _ = await Task.WhenAll(holders).ConfigureAwait(true);
        hasher.Verifications.Should().Be(1);
    }

    [Theory]
    [InlineData("local", Secret, AuthStatus.Ok, 1)]
    [InlineData("local", "wrong", AuthStatus.InvalidCredentials, 0)]
    [InlineData("other", Secret, AuthStatus.InvalidCredentials, 0)]
    [InlineData("local", "", AuthStatus.InvalidCredentials, 0)]
    public async Task SignIn_Singleplayer_AnswersAndCostsAsTheTableSays(string name, string password, AuthStatus answer, int hashes)
    {
        InMemoryAccountStore accounts = new();
        CountingHasher hasher = new();
        using TestAccounts services = new(accounts, hasher: hasher, singleplayer: new SingleplayerAuthOptions(true, Secret));

        AuthOutcome outcome = await services.SignIn.LoginAsync(name, password, WireProtocol.Version, "127.0.0.1").ConfigureAwait(true);

        outcome.Status.Should().Be(answer);
        hasher.Hashes.Should().Be(hashes, "only the account's creation makes a verifier, one nobody can open");
        hasher.Verifications.Should().Be(0, "the launch secret is compared, not hashed");
        (await accounts.FindByUsernameAsync("LOCAL").ConfigureAwait(true) is not null).Should().Be(answer == AuthStatus.Ok);
    }

    /// <summary>One account, and what the stored row says when it is read again.</summary>
    private sealed class AccountStoreOfOne : IAccountStore
    {
        public AccountRecord Account { get; set; } =
            new(Guid.NewGuid(), Name, Name.ToUpperInvariant(), new PasswordVerifier("stored"), DateTimeOffset.UnixEpoch, IsBanned: false);

        public Func<AccountRecord, AccountRecord> Stored { get; set; } = static account => account;

        public Task<AccountRecord?> FindByUsernameAsync(string normalizedUsername, CancellationToken ct = default) =>
            Task.FromResult(normalizedUsername == this.Account.NormalizedUsername ? this.Account : null);

        public Task<AccountRecord?> FindByIdAsync(Guid accountId, CancellationToken ct = default) =>
            Task.FromResult(accountId == this.Account.Id ? this.Account : null);

        public Task<AccountRecord?> FindStoredByIdAsync(Guid accountId, CancellationToken ct = default) =>
            Task.FromResult(accountId == this.Account.Id ? this.Stored(this.Account) : null);

        public Task<bool> TryCreateAsync(AccountRecord account, CancellationToken ct = default) => throw new NotSupportedException();

        public Task<bool> TryChangePasswordAsync(Guid accountId, PasswordVerifier expected, PasswordVerifier verifier, CancellationToken ct = default) =>
            throw new NotSupportedException();

        public Task<bool> TryRenewPasswordAsync(Guid accountId, PasswordVerifier expected, PasswordVerifier renewed, CancellationToken ct = default) =>
            throw new NotSupportedException();

        public Task<bool> SetRoleAsync(Guid accountId, string roleId, CancellationToken ct = default) => throw new NotSupportedException();

        public Task<bool> SetBannedAsync(Guid accountId, bool isBanned, CancellationToken ct = default) => throw new NotSupportedException();
    }

    private sealed class CountingHasher : IPasswordHasher
    {
        private int _hashes;
        private int _verifications;

        public int Hashes => Volatile.Read(ref _hashes);

        public int Verifications => Volatile.Read(ref _verifications);

        public PasswordVerifier Hash(string password)
        {
            _ = Interlocked.Increment(ref _hashes);
            return new PasswordVerifier("made");
        }

        public PasswordCheck Verify(string password, PasswordVerifier verifier)
        {
            _ = Interlocked.Increment(ref _verifications);
            return password == Right && verifier.Stored == "stored" ? PasswordCheck.Right : PasswordCheck.Wrong;
        }
    }
}

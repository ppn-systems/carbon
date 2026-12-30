// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Identity;
using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.Security;
using Carbon.Application.Identity;
using Carbon.Contracts.Common.Wire;
using Carbon.Contracts.Identity.SignIn;
using Carbon.Host.Security;
using Carbon.Testing;
using FluentAssertions;
using Nalix.Abstractions.Primitives;
using Nalix.Codec.Security.Hashing;
using Nalix.Environment.Random;
using NSubstitute;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>Remember-me tokens (ADR-037): issue, sign in, expire, revoke, and store only a hash.</summary>
public sealed class RememberTokenTests
{
    [Fact]
    public async Task LoginWithRememberTokenAsync_WithIssuedToken_SignsInTheAccount()
    {
        using Harness h = new();
        using TestAccounts auth = h.CreateService();

        RememberTokenIssue issued = await auth.RememberTokens.IssueAsync(h.Account.Id).ConfigureAwait(true);
        AuthOutcome outcome = await auth.SignIn.LoginWithRememberTokenAsync(issued.Token, WireProtocol.Version).ConfigureAwait(true);

        issued.Token.IsZero.Should().BeFalse("the token is 32 random bytes");
        issued.ExpiresAtUtc.Should().Be(h.Time.GetUtcNow() + RememberTokenIssuer.RememberTokenLifetime);
        outcome.Status.Should().Be(AuthStatus.Ok, "a freshly issued token signs in");
        outcome.AccountId.Should().Be(h.Account.Id);
    }

    [Fact]
    public async Task IssueRememberTokenAsync_StoresOnlyTheKeccak256OfTheToken()
    {
        using Harness h = new();
        using TestAccounts auth = h.CreateService();

        RememberTokenIssue issued = await auth.RememberTokens.IssueAsync(h.Account.Id).ConfigureAwait(true);

        RememberTokenRecord stored = h.Snapshot().Should().ContainSingle().Subject;
        (stored.TokenHash == Keccak256.HashDataToFixed(issued.Token.AsSpan())).Should().BeTrue("the server keeps the hash, never the token");
        (stored.TokenHash == issued.Token).Should().BeFalse();
    }

    [Fact]
    public async Task LoginWithRememberTokenAsync_AfterRevoke_RejectsOnlyTheRevokedToken()
    {
        using Harness h = new();
        using TestAccounts auth = h.CreateService();
        RememberTokenIssue issued = await auth.RememberTokens.IssueAsync(h.Account.Id).ConfigureAwait(true);
        RememberTokenIssue otherDevice = await auth.RememberTokens.IssueAsync(h.Account.Id).ConfigureAwait(true);

        await auth.RememberTokens.RevokeAsync(issued.Token).ConfigureAwait(true);
        AuthOutcome outcome = await auth.SignIn.LoginWithRememberTokenAsync(issued.Token, WireProtocol.Version).ConfigureAwait(true);

        outcome.Status.Should().Be(AuthStatus.InvalidCredentials, "log out revokes the token on the server");
        h.Count().Should().Be(1, "only the logged-out device's token is deleted");
        (await auth.SignIn.LoginWithRememberTokenAsync(otherDevice.Token, WireProtocol.Version).ConfigureAwait(true))
            .Status.Should().Be(AuthStatus.Ok, "other remembered devices stay signed in");
    }

    [Fact]
    public async Task LoginWithRememberTokenAsync_AfterLifetime_RejectsAndDeletesTheToken()
    {
        using Harness h = new();
        using TestAccounts auth = h.CreateService();
        RememberTokenIssue issued = await auth.RememberTokens.IssueAsync(h.Account.Id).ConfigureAwait(true);

        h.Time.Advance(RememberTokenIssuer.RememberTokenLifetime);
        AuthOutcome outcome = await auth.SignIn.LoginWithRememberTokenAsync(issued.Token, WireProtocol.Version).ConfigureAwait(true);

        outcome.Status.Should().Be(AuthStatus.InvalidCredentials, "an expired token must type the password again");
        h.Count().Should().Be(0, "the expired row is cleaned up");
    }

    [Fact]
    public async Task LoginWithRememberTokenAsync_ForBannedAccount_ReturnsLocked()
    {
        using Harness h = new();
        using TestAccounts auth = h.CreateService();
        RememberTokenIssue issued = await auth.RememberTokens.IssueAsync(h.Account.Id).ConfigureAwait(true);
        h.Accounts.FindStoredByIdAsync(h.Account.Id, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<AccountRecord?>(h.Account with { IsBanned = true }));

        AuthOutcome outcome = await auth.SignIn.LoginWithRememberTokenAsync(issued.Token, WireProtocol.Version).ConfigureAwait(true);

        outcome.Status.Should().Be(AuthStatus.Locked, "a ban applies to remembered devices too");
    }

    [Fact]
    public async Task LoginWithRememberTokenAsync_WithWrongTokenOfTheRightLength_RejectsIt()
    {
        using Harness h = new();
        using TestAccounts auth = h.CreateService();
        RememberTokenIssue issued = await auth.RememberTokens.IssueAsync(h.Account.Id).ConfigureAwait(true);
        byte[] nearMiss = issued.Token.ToByteArray();
        nearMiss[^1] ^= 0x01;

        (await auth.SignIn.LoginWithRememberTokenAsync(new Bytes32(nearMiss), WireProtocol.Version).ConfigureAwait(true))
            .Status.Should().Be(AuthStatus.InvalidCredentials, "one flipped bit is a different token");
        (await auth.SignIn.LoginWithRememberTokenAsync(new Bytes32(Csprng.GetBytes(Bytes32.Size)), WireProtocol.Version).ConfigureAwait(true))
            .Status.Should().Be(AuthStatus.InvalidCredentials, "an unknown token signs in nobody");
        (await auth.SignIn.LoginWithRememberTokenAsync(Bytes32.Zero, WireProtocol.Version).ConfigureAwait(true))
            .Status.Should().Be(AuthStatus.InvalidCredentials, "a missing token signs in nobody");
    }

    [Fact]
    public async Task LoginWithRememberTokenAsync_WithOldClientVersion_ReturnsProtocolMismatch()
    {
        using Harness h = new();
        using TestAccounts auth = h.CreateService();
        RememberTokenIssue issued = await auth.RememberTokens.IssueAsync(h.Account.Id).ConfigureAwait(true);

        AuthOutcome outcome = await auth.SignIn.LoginWithRememberTokenAsync(issued.Token, 999).ConfigureAwait(true);

        outcome.Status.Should().Be(AuthStatus.ProtocolMismatch);
    }

    [Fact]
    public async Task IssueRememberTokenAsync_BeyondThePerAccountCap_DropsTheOldestToken()
    {
        using Harness h = new();
        using TestAccounts auth = h.CreateService();
        RememberTokenIssue oldest = await auth.RememberTokens.IssueAsync(h.Account.Id).ConfigureAwait(true);
        for (int i = 0; i < RememberTokenIssuer.MaxRememberTokensPerAccount; i++)
        {
            _ = await auth.RememberTokens.IssueAsync(h.Account.Id).ConfigureAwait(true);
        }

        h.Count().Should().Be(RememberTokenIssuer.MaxRememberTokensPerAccount, "asking again and again must not grow the table");
        (await auth.SignIn.LoginWithRememberTokenAsync(oldest.Token, WireProtocol.Version).ConfigureAwait(true))
            .Status.Should().Be(AuthStatus.InvalidCredentials, "the oldest device is forgotten first");
    }

    [Fact]
    public async Task RememberTokenStore_IssueSignInRevoke_RoundTripsThroughTheDatabase()
    {
        using TestDatabase database = TestDatabase.Create();
        using CarbonDatabase stores = database.Open();
        Bytes32 tokenCopy;
        {
            RememberTokenStore tokens = database.RememberTokens;
            using TestAccounts auth = new(database.Accounts, database.Characters, new Pbkdf2PasswordHasher(), rememberTokens: tokens);
            AuthOutcome registered = await auth.Registration.RegisterAsync("remembered", "secret-pass", WireProtocol.Version, clientAddress: null).ConfigureAwait(true);

            RememberTokenIssue first = await auth.RememberTokens.IssueAsync(registered.AccountId).ConfigureAwait(true);
            RememberTokenIssue second = await auth.RememberTokens.IssueAsync(registered.AccountId).ConfigureAwait(true);
            AuthOutcome signedIn = await auth.SignIn.LoginWithRememberTokenAsync(first.Token, WireProtocol.Version).ConfigureAwait(true);
            await auth.RememberTokens.RevokeAsync(first.Token).ConfigureAwait(true);
            AuthOutcome afterRevoke = await auth.SignIn.LoginWithRememberTokenAsync(first.Token, WireProtocol.Version).ConfigureAwait(true);
            AuthOutcome otherDevice = await auth.SignIn.LoginWithRememberTokenAsync(second.Token, WireProtocol.Version).ConfigureAwait(true);

            signedIn.Status.Should().Be(AuthStatus.Ok);
            signedIn.AccountId.Should().Be(registered.AccountId);
            afterRevoke.Status.Should().Be(AuthStatus.InvalidCredentials, "the revoked row is deleted");
            otherDevice.Status.Should().Be(AuthStatus.Ok, "revoking one device leaves the others signed in");
            (await tokens.FindAsync(Keccak256.HashDataToFixed(second.Token.AsSpan())).ConfigureAwait(true)).Should().NotBeNull();
            tokenCopy = second.Token;
        }

        foreach (string file in Directory.GetFiles(database.Directory!, "*", SearchOption.AllDirectories))
        {
            (await File.ReadAllBytesAsync(file).ConfigureAwait(true)).AsSpan().IndexOf(tokenCopy.AsSpan()).Should().Be(-1, "the database holds only token hashes");
        }
    }

    [Fact]
    public async Task RememberTokenStore_BeyondThePerAccountCap_DropsTheOldestRow()
    {
        using TestDatabase database = TestDatabase.Create();
        using CarbonDatabase stores = database.Open();
        using TestAccounts auth = new(database.Accounts, database.Characters, new Pbkdf2PasswordHasher(), rememberTokens: database.RememberTokens);
        AuthOutcome registered = await auth.Registration.RegisterAsync("many_devices", "secret-pass", WireProtocol.Version, clientAddress: null).ConfigureAwait(true);
        RememberTokenIssue oldest = await auth.RememberTokens.IssueAsync(registered.AccountId).ConfigureAwait(true);
        RememberTokenIssue newest = oldest;
        for (int i = 0; i < RememberTokenIssuer.MaxRememberTokensPerAccount; i++)
        {
            newest = await auth.RememberTokens.IssueAsync(registered.AccountId).ConfigureAwait(true);
        }

        (await auth.SignIn.LoginWithRememberTokenAsync(oldest.Token, WireProtocol.Version).ConfigureAwait(true))
            .Status.Should().Be(AuthStatus.InvalidCredentials, "the database keeps only the newest tokens per account");
        (await auth.SignIn.LoginWithRememberTokenAsync(newest.Token, WireProtocol.Version).ConfigureAwait(true))
            .Status.Should().Be(AuthStatus.Ok);
    }

    private sealed class Harness : IDisposable
    {
        private readonly CarbonDatabase _db = CarbonDatabase.CreateInMemory();

        public Harness()
        {
            this.Account = new AccountRecord(Guid.NewGuid(), "hero", "HERO", new PasswordVerifier(string.Empty), this.Time.GetUtcNow(), IsBanned: false);
            _ = _db.Accounts.TryCreateAsync(this.Account).GetAwaiter().GetResult();
        }

        public AccountRecord Account { get; }

        public AccountStore Accounts => _db.Accounts;

        public RememberTokenStore Tokens => _db.RememberTokens;

        public ManualClock Time { get; } = new(new DateTimeOffset(2026, 11, 27, 12, 0, 0, TimeSpan.Zero));

        public List<RememberTokenRecord> Snapshot() => _db.Read(static snap =>
        {
            List<RememberTokenRecord> list = [];
            foreach (Carbon.Application.Data.Tables.Identity.RememberToken row in snap.Scan<ulong, Carbon.Application.Data.Tables.Identity.RememberToken>())
            {
                list.Add(new RememberTokenRecord(row.TokenHash, row.AccountId, DateTimeOffset.FromUnixTimeMilliseconds(row.ExpiresAtMs)));
            }

            return list;
        });

        public int Count() => this.Snapshot().Count;

        public TestAccounts CreateService() =>
            new(this.Accounts, _db.Characters, Substitute.For<IPasswordHasher>(), this.Time, rememberTokens: this.Tokens);

        public void Dispose() => _db.Dispose();
    }
}

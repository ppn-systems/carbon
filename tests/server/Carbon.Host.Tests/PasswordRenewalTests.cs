// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Buffers.Binary;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Identity;
using Carbon.Abstractions.Persistence.Identity;
using Carbon.Abstractions.Security;
using Carbon.Contracts.Common.Wire;
using Carbon.Contracts.Identity.SignIn;
using Carbon.Hosting.Security;
using Carbon.Testing;
using FluentAssertions;
using Nalix.Abstractions.Primitives;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>A right sign-in at an old cost renews the stored value (ADR-131 D4, D5), on the stores a server runs on.</summary>
[Collection(PasswordCostTestGroup.Name)]
public sealed class PasswordRenewalTests
{
    private const string Username = "renewed";
    private const string Password = "correct horse";
    private const int Old = 1_000;
    private const int Raised = 2_000;

    private static readonly TimeSpan s_patience = TimeSpan.FromSeconds(30);

    [Fact]
    public async Task Login_AfterTheCostWentUp_StoresTheNewCostAndKeepsTheRememberToken()
    {
        using PasswordCost cost = new(Old);
        using Server server = await Server.StartAsync().ConfigureAwait(true);
        Bytes32 token = (await server.Auth.RememberTokens.IssueAsync(server.Account).ConfigureAwait(true)).Token;
        cost.Set(Raised);

        (await server.SignInAsync().ConfigureAwait(true)).Should().Be(AuthStatus.Ok);
        await Eventually.UntilAsync(
            () => server.StoredRoundsAsync().GetAwaiter().GetResult() == Raised,
            "the renewal of the verifier ends").ConfigureAwait(true);

        (await server.StoredRoundsAsync().ConfigureAwait(true)).Should().Be(Raised);
        (await server.SignInWithAsync(token).ConfigureAwait(true)).Should().Be(AuthStatus.Ok);
        (await server.SignInAsync().ConfigureAwait(true)).Should().Be(AuthStatus.Ok);
        server.Hasher.Hashes.Should().Be(2, "the registration and one renewal");
    }

    [Fact]
    public async Task Login_AfterTheCostWentDown_SignsInAndLeavesTheStoredValue()
    {
        using PasswordCost cost = new(Raised);
        using Server server = await Server.StartAsync().ConfigureAwait(true);
        cost.Set(Old);

        (await server.SignInAsync().ConfigureAwait(true)).Should().Be(AuthStatus.Ok);

        await Task.Delay(500).ConfigureAwait(true);
        (await server.StoredRoundsAsync().ConfigureAwait(true)).Should().Be(Raised);
    }

    [Fact]
    public async Task Login_RenewalStillHashing_HasItsAnswer()
    {
        using PasswordCost cost = new(Old);
        using Server server = await Server.StartAsync().ConfigureAwait(true);
        cost.Set(Raised);
        using ManualResetEventSlim release = new();
        server.Hasher.HoldHash = release;

        AuthStatus status = await Eventually.CompletesAsync(server.SignInAsync(), "the sign-in is answered").ConfigureAwait(true);

        status.Should().Be(AuthStatus.Ok);
        release.Set();
        await Eventually.UntilAsync(
            () => server.StoredRoundsAsync().GetAwaiter().GetResult() == Raised,
            "the renewal of the verifier ends").ConfigureAwait(true);
    }

    private sealed class Server : IDisposable
    {
        private readonly CarbonDatabase _stores;

        private Server(TestDatabase database, CarbonDatabase stores)
        {
            this.Database = database;
            _stores = stores;
            this.Auth = new TestAccounts(
                database.Accounts,
                database.Characters,
                this.Hasher,
                rememberTokens: database.RememberTokens,
                logger: this.Log);
        }

        public TestDatabase Database { get; }

        public HeldHasher Hasher { get; } = new();

        public MailFixture.LogLines Log { get; } = new();

        public TestAccounts Auth { get; }

        public Guid Account { get; private set; }

        public static async Task<Server> StartAsync()
        {
            TestDatabase database = TestDatabase.Create();
            Server server = new(database, database.Open());
            AuthOutcome registered = await server.Auth.Registration.RegisterAsync(Username, Password, WireProtocol.Version, clientAddress: null).ConfigureAwait(true);
            registered.Status.Should().Be(AuthStatus.Ok);
            server.Account = registered.AccountId;
            return server;
        }

        public async Task<AuthStatus> SignInAsync(string password = Password) =>
            (await this.Auth.SignIn.LoginAsync(Username, password, WireProtocol.Version, clientAddress: null).ConfigureAwait(true)).Status;

        public async Task<AuthStatus> SignInWithAsync(Bytes32 token) =>
            (await this.Auth.SignIn.LoginWithRememberTokenAsync(token, WireProtocol.Version).ConfigureAwait(true)).Status;

        public async Task<int> StoredRoundsAsync()
        {
            AccountRecord account = (await this.Database.Accounts.FindByIdAsync(this.Account).ConfigureAwait(true))!;
            return BinaryPrimitives.ReadInt32LittleEndian(Convert.FromBase64String(account.PasswordVerifier.Stored).AsSpan(1));
        }

        public void Dispose()
        {
            this.Auth.Dispose();
            _stores.Dispose();
            this.Database.Dispose();
        }
    }

    /// <summary>The real hasher, counting the hashes and able to hold one back.</summary>
    private sealed class HeldHasher : IPasswordHasher
    {
        private readonly Pbkdf2PasswordHasher _inner = new();
        private int _hashes;

        public int Hashes => Volatile.Read(ref _hashes);

        public ManualResetEventSlim? HoldHash { get; set; }

        public PasswordVerifier Hash(string password)
        {
            _ = Interlocked.Increment(ref _hashes);
            _ = this.HoldHash?.Wait(s_patience);
            return _inner.Hash(password);
        }

        public PasswordCheck Verify(string password, PasswordVerifier verifier) => _inner.Verify(password, verifier);
    }
}

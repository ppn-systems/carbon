// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Buffers.Binary;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Identity;
using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.Security;
using Carbon.Contracts.Common.Wire;
using Carbon.Contracts.Identity.SignIn;
using Carbon.Host.Security;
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
    private static readonly TimeSpan s_quiet = TimeSpan.FromMilliseconds(500);

    [Fact]
    public async Task Login_AfterTheCostWentUp_StoresTheNewCostAndKeepsTheRememberToken()
    {
        using PasswordCost cost = new(Old);
        using Server server = await Server.StartAsync().ConfigureAwait(true);
        Bytes32 token = (await server.Auth.RememberTokens.IssueAsync(server.Account).ConfigureAwait(true)).Token;
        cost.Set(Raised);

        (await server.SignInAsync().ConfigureAwait(true)).Should().Be(AuthStatus.Ok);
        (await Eventually.CompletesAsync(server.Store.Renewed(0), "the renewal of the verifier ends").ConfigureAwait(true)).Should().BeTrue();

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

        (await Task.WhenAny(server.Store.Renewed(0), Task.Delay(s_quiet)).ConfigureAwait(true)).Should().NotBeSameAs(server.Store.Renewed(0));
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
        server.Store.Renewed(0).IsCompleted.Should().BeFalse("the hash is still held");
        release.Set();
        (await Eventually.CompletesAsync(server.Store.Renewed(0), "the renewal of the verifier ends").ConfigureAwait(true)).Should().BeTrue();
    }

    [Fact]
    public async Task Login_TwiceAtOnce_RenewsOnce()
    {
        using PasswordCost cost = new(Old);
        using Server server = await Server.StartAsync().ConfigureAwait(true);
        cost.Set(Raised);
        server.Store.Hold();

        AuthStatus[] both = await Eventually.CompletesAsync(Task.WhenAll(server.SignInAsync(), server.SignInAsync()), "the sign-in is answered").ConfigureAwait(true);
        _ = await Eventually.CompletesAsync(server.Store.Asked(0), "the store is asked to renew").ConfigureAwait(true);
        (await server.SignInAsync().ConfigureAwait(true)).Should().Be(AuthStatus.Ok);

        both.Should().AllBeEquivalentTo(AuthStatus.Ok);
        (await Task.WhenAny(server.Store.Asked(1), Task.Delay(s_quiet)).ConfigureAwait(true)).Should().NotBeSameAs(server.Store.Asked(1));
        server.Store.Release();
        (await Eventually.CompletesAsync(server.Store.Renewed(0), "the renewal of the verifier ends").ConfigureAwait(true)).Should().BeTrue();
        server.Hasher.Hashes.Should().Be(2, "the registration and one renewal");
    }

    [Fact]
    public async Task Renewal_PasswordChangedBetweenTheCheckAndTheWrite_DoesNotOverwriteIt()
    {
        using PasswordCost cost = new(Old);
        using Server server = await Server.StartAsync().ConfigureAwait(true);
        cost.Set(Raised);
        server.Store.Hold();
        (await server.SignInAsync().ConfigureAwait(true)).Should().Be(AuthStatus.Ok);
        PasswordVerifier checkedAgainst = await Eventually.CompletesAsync(server.Store.Asked(0), "the store is asked to renew").ConfigureAwait(true);

        PasswordVerifier changed = server.Hasher.Hash("another password");
        server.Store.SuppressHook = true;
        (await server.Database.Accounts.TryChangePasswordAsync(server.Account, checkedAgainst, changed).ConfigureAwait(true)).Should().BeTrue();
        server.Store.SuppressHook = false;
        server.Store.Release();

        (await Eventually.CompletesAsync(server.Store.Renewed(0), "the renewal of the verifier ends").ConfigureAwait(true)).Should().BeFalse();
        (await server.SignInAsync().ConfigureAwait(true)).Should().Be(AuthStatus.InvalidCredentials);
        (await server.SignInAsync("another password").ConfigureAwait(true)).Should().Be(AuthStatus.Ok);
    }

    [Fact]
    public async Task Renewal_WriteFails_LogsTheAccountAndTheNextSignInTriesAgain()
    {
        using PasswordCost cost = new(Old);
        using Server server = await Server.StartAsync().ConfigureAwait(true);
        cost.Set(Raised);
        server.Store.FailOnce();

        (await server.SignInAsync().ConfigureAwait(true)).Should().Be(AuthStatus.Ok);
        using CancellationTokenSource patience = new(s_patience);
        while (!server.Store.Renewed(1).IsCompleted)
        {
            // Refused as already running until the failed one has ended.
            patience.Token.ThrowIfCancellationRequested();
            (await server.SignInAsync().ConfigureAwait(true)).Should().Be(AuthStatus.Ok);
            _ = await Task.WhenAny(server.Store.Renewed(1), Task.Delay(50, patience.Token)).ConfigureAwait(true);
        }

        server.Log.All.Should().Contain("password_renewal_failed").And.Contain(server.Account.ToString()).And.NotContain(Password);
        (await server.StoredRoundsAsync().ConfigureAwait(true)).Should().Be(Raised);
    }

    private sealed class Server : IDisposable
    {
        private readonly CarbonDatabase _stores;

        private Server(TestDatabase database, CarbonDatabase stores)
        {
            this.Database = database;
            _stores = stores;
            this.Store = new RenewalStore(stores, () => this.Account);
            this.Auth = new TestAccounts(
                database.Accounts,
                database.Characters,
                this.Hasher,
                rememberTokens: database.RememberTokens,
                logger: this.Log);
        }

        public TestDatabase Database { get; }

        public RenewalStore Store { get; }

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

    /// <summary>Hooks into <see cref="CarbonDatabase"/> to observe and gate password renewal writes.</summary>
    private sealed class RenewalStore
    {
        private readonly TaskCompletionSource<PasswordVerifier>[] _asked = [Signal<PasswordVerifier>(), Signal<PasswordVerifier>()];
        private readonly TaskCompletionSource<bool>[] _renewed = [Signal<bool>(), Signal<bool>()];
        private readonly CarbonDatabase _db;
        private readonly Func<Guid> _accountId;
        private TaskCompletionSource? _held;
        private bool _fail;
        private int _calls;

        public RenewalStore(CarbonDatabase db, Func<Guid> accountId)
        {
            _db = db;
            _accountId = accountId;
            _db.BeforeWriteHook = (table, op) =>
            {
                if (this.SuppressHook || table != "accounts" || op != "UPDATE")
                {
                    return;
                }

                int call = Math.Min(Interlocked.Increment(ref _calls) - 1, _asked.Length - 1);
                PasswordVerifier current = _db.Accounts.FindStoredByIdAsync(_accountId()).GetAwaiter().GetResult()!.PasswordVerifier;
                _ = _asked[call].TrySetResult(current);
                if (_fail && _held is null)
                {
                    _fail = false;
                    _ = _renewed[call].TrySetResult(false);
                    throw new InvalidOperationException("the database is away");
                }
            };
            _db.AsyncWriteGate = async (table, op, ct) =>
            {
                if (this.SuppressHook || table != "accounts" || op != "UPDATE")
                {
                    return;
                }

                if (Interlocked.Exchange(ref _held, null) is { } held)
                {
                    await Eventually.CompletesAsync(held.Task, "the test releases the held store", ct).ConfigureAwait(false);
                }

                if (_fail)
                {
                    _fail = false;
                    int call = Math.Min(Volatile.Read(ref _calls) - 1, _renewed.Length - 1);
                    _ = _renewed[call].TrySetResult(false);
                    throw new InvalidOperationException("the database is away");
                }
            };
            _db.AfterWriteHook = (table, op) =>
            {
                if (this.SuppressHook || table != "accounts" || op != "UPDATE")
                {
                    return;
                }

                int call = Math.Min(Volatile.Read(ref _calls) - 1, _renewed.Length - 1);
                AccountRecord stored = _db.Accounts.FindStoredByIdAsync(_accountId()).GetAwaiter().GetResult()!;
                int rounds = BinaryPrimitives.ReadInt32LittleEndian(Convert.FromBase64String(stored.PasswordVerifier.Stored).AsSpan(1));
                _ = _renewed[call].TrySetResult(rounds == Raised);
            };
        }

        public bool SuppressHook { get; set; }

        public Task<PasswordVerifier> Asked(int call) => _asked[call].Task;

        public Task<bool> Renewed(int call) => _renewed[call].Task;

        public void Hold() => _held = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        public void Release() => _held?.TrySetResult();

        public void FailOnce() => _fail = true;

        private static TaskCompletionSource<T> Signal<T>() => new(TaskCreationOptions.RunContinuationsAsynchronously);
    }
}

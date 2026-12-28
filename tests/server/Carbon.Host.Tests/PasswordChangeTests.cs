// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Abstractions.Commands;
using Carbon.Testing;
using Nalix.Abstractions.Security;
using Nalix.Abstractions.Networking.Packets;
using Carbon.Handlers.Identity;
using Carbon.Contracts.Common.Wire;
using Carbon.Contracts.Identity.Passwords;
using Carbon.Contracts.Identity.Passwords.C2S;
using Carbon.Contracts.Identity.SignIn;
using System.Reflection;
using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Identity;
using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.Security;
using Carbon.Application.Identity;
using Carbon.Infrastructure.Persistence;
using Carbon.Infrastructure.Security;
using FluentAssertions;
using Nalix.Abstractions.Primitives;
using NSubstitute;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>Changing the password and signing the other devices out (ADR-127), on the stores a server runs on.</summary>
public sealed class PasswordChangeTests
{
    private const string Username = "ivy";
    private const string Old = "old-password";
    private const string New = "new-password";
    private const ulong KeptConnection = 1UL;
    private const string Address = "203.0.113.7";

    [Theory]
    [OnEachProvider]
    public async Task Change_Accepted_OnlyTheNewPasswordSignsInAndNoTokenIsLeft(DatabaseProvider provider)
    {
        using Server server = await Server.StartAsync(provider).ConfigureAwait(true);
        Guid account = await server.RegisterAsync().ConfigureAwait(true);
        Bytes32 token = (await server.Auth.RememberTokens.IssueAsync(account).ConfigureAwait(true)).Token;
        (await server.SignInWithAsync(token).ConfigureAwait(true)).Should().Be(AuthStatus.Ok, "the token is now in the server's cache");
        (await server.SignInAsync(Old).ConfigureAwait(true)).Should().Be(AuthStatus.Ok);

        (await server.ChangeAsync(account, Old, New).ConfigureAwait(true)).Should().Be(PasswordChangeCode.Ok);

        (await server.SignInWithAsync(token).ConfigureAwait(true)).Should().Be(AuthStatus.InvalidCredentials);
        (await server.SignInAsync(Old).ConfigureAwait(true)).Should().Be(AuthStatus.InvalidCredentials);
        (await server.SignInAsync(New).ConfigureAwait(true)).Should().Be(AuthStatus.Ok);
        server.Auth.Kicked.Contains(account).Should().BeFalse("the new password may sign in on another device at once");
    }

    [Theory]
    [OnEachProvider]
    public async Task SignOutOnly_KeepsThePasswordDropsTheTokensAndKeepsTheOthersOut(DatabaseProvider provider)
    {
        using Server server = await Server.StartAsync(provider).ConfigureAwait(true);
        Guid account = await server.RegisterAsync().ConfigureAwait(true);
        Bytes32 token = (await server.Auth.RememberTokens.IssueAsync(account).ConfigureAwait(true)).Token;
        (await server.SignInWithAsync(token).ConfigureAwait(true)).Should().Be(AuthStatus.Ok);

        (await server.ChangeAsync(account, Old, string.Empty).ConfigureAwait(true)).Should().Be(PasswordChangeCode.Ok);

        (await server.SignInWithAsync(token).ConfigureAwait(true)).Should().Be(AuthStatus.InvalidCredentials);
        (await server.SignInAsync(Old).ConfigureAwait(true)).Should().Be(AuthStatus.Locked, "a client holding the password would come straight back");
        server.Time.Advance(KickedAccounts.Duration);
        (await server.SignInAsync(Old).ConfigureAwait(true)).Should().Be(AuthStatus.Ok, "the password did not change");
    }

    [Theory]
    [OnEachProvider("not-the-password", New, PasswordChangeCode.WrongPassword)]
    [OnEachProvider("", New, PasswordChangeCode.WrongPassword)]
    [OnEachProvider("not-the-password", "", PasswordChangeCode.WrongPassword)]
    [OnEachProvider(Old, "12345", PasswordChangeCode.InvalidNewPassword)]
    [OnEachProvider(Old, Old, PasswordChangeCode.SamePassword)]
    public async Task Change_Refused_ChangesNothing(DatabaseProvider provider, string current, string next, PasswordChangeCode expected)
    {
        using Server server = await Server.StartAsync(provider).ConfigureAwait(true);
        Guid account = await server.RegisterAsync().ConfigureAwait(true);
        Bytes32 token = (await server.Auth.RememberTokens.IssueAsync(account).ConfigureAwait(true)).Token;

        (await server.ChangeAsync(account, current, next).ConfigureAwait(true)).Should().Be(expected);

        (await server.SignInWithAsync(token).ConfigureAwait(true)).Should().Be(AuthStatus.Ok);
        (await server.SignInAsync(Old).ConfigureAwait(true)).Should().Be(AuthStatus.Ok);
    }

    [Theory]
    [InlineData(6, PasswordChangeCode.Ok)]
    [InlineData(128, PasswordChangeCode.Ok)]
    [InlineData(129, PasswordChangeCode.InvalidNewPassword)]
    public async Task Change_NewPasswordLength_IsBounded(int length, PasswordChangeCode expected)
    {
        using Server server = await Server.StartAsync(DatabaseProvider.Sqlite).ConfigureAwait(true);
        Guid account = await server.RegisterAsync().ConfigureAwait(true);

        (await server.ChangeAsync(account, Old, new string('n', length)).ConfigureAwait(true)).Should().Be(expected);
    }

    [Fact]
    public async Task Change_SixthTryInTheWindow_IsRefusedUntilItExpires()
    {
        using Server server = await Server.StartAsync(DatabaseProvider.Sqlite).ConfigureAwait(true);
        Guid account = await server.RegisterAsync().ConfigureAwait(true);
        for (int i = 0; i < 5; i++)
        {
            (await server.ChangeAsync(account, Old, Old).ConfigureAwait(true)).Should().Be(PasswordChangeCode.SamePassword);
        }

        server.Time.Advance(TimeSpan.FromMinutes(15) - TimeSpan.FromSeconds(1));
        (await server.ChangeAsync(account, Old, New).ConfigureAwait(true)).Should().Be(PasswordChangeCode.TooManyTries);
        server.Time.Advance(TimeSpan.FromSeconds(1));
        (await server.ChangeAsync(account, Old, New).ConfigureAwait(true)).Should().Be(PasswordChangeCode.Ok);
    }

    [Fact]
    public async Task Change_WrongPasswords_CountAgainstTheSignInThrottle()
    {
        using Server server = await Server.StartAsync(DatabaseProvider.Sqlite).ConfigureAwait(true);
        Guid account = await server.RegisterAsync().ConfigureAwait(true);
        for (int i = 0; i < 4; i++)
        {
            (await server.ChangeAsync(account, "wrong-one", New).ConfigureAwait(true)).Should().Be(PasswordChangeCode.WrongPassword);
        }

        (await server.SignInAsync("wrong-one").ConfigureAwait(true)).Should().Be(AuthStatus.InvalidCredentials);

        (await server.SignInAsync(Old).ConfigureAwait(true)).Should().Be(AuthStatus.Locked, "four changes and one sign-in are five failures");
    }

    [Fact]
    public async Task Change_WrongPasswordsSentWithSignInsAtOnce_ShareTheirChecks()
    {
        using Server server = await Server.StartAsync(DatabaseProvider.Sqlite).ConfigureAwait(true);
        Guid account = await server.RegisterAsync().ConfigureAwait(true);

        Task<PasswordChangeCode>[] changes = [.. Enumerable.Range(0, 5).Select(_ => server.ChangeAsync(account, "wrong-one", New))];
        Task<AuthStatus>[] signIns = [.. Enumerable.Range(0, 5).Select(_ => server.SignInAsync("wrong-one"))];
        PasswordChangeCode[] changed = await Task.WhenAll(changes).ConfigureAwait(true);
        AuthStatus[] signedIn = await Task.WhenAll(signIns).ConfigureAwait(true);

        int checkedPasswords = changed.Count(code => code == PasswordChangeCode.WrongPassword) +
            signedIn.Count(status => status == AuthStatus.InvalidCredentials);
        checkedPasswords.Should().Be(LoginRateLimiter.MaxFailedLoginsPerWindow);
    }

    [Fact]
    public async Task Change_AccountOrAddressLockedBySignIns_IsRefused()
    {
        using Server server = await Server.StartAsync(DatabaseProvider.Sqlite).ConfigureAwait(true);
        Guid account = await server.RegisterAsync().ConfigureAwait(true);
        for (int i = 0; i < 20; i++)
        {
            _ = await server.Auth.SignIn.LoginAsync("nobody" + i, "wrong-one", WireProtocol.Version, Address).ConfigureAwait(true);
        }

        (await server.ChangeAsync(account, Old, New, Address).ConfigureAwait(true)).Should().Be(PasswordChangeCode.TooManyTries);

        for (int i = 0; i < 5; i++)
        {
            _ = await server.SignInAsync("wrong-one").ConfigureAwait(true);
        }

        (await server.ChangeAsync(account, Old, New).ConfigureAwait(true)).Should().Be(PasswordChangeCode.TooManyTries, "the sign-ins came from the same unknown address");
    }

    [Fact]
    public async Task Change_WrongPasswordsFromOneAddress_LockThatAddress()
    {
        using Server server = await Server.StartAsync(DatabaseProvider.Sqlite).ConfigureAwait(true);
        Guid account = await server.RegisterAsync().ConfigureAwait(true);
        for (int i = 0; i < 19; i++)
        {
            _ = await server.Auth.SignIn.LoginAsync("nobody" + i, "wrong-one", WireProtocol.Version, Address).ConfigureAwait(true);
        }

        (await server.ChangeAsync(account, "wrong-one", New, Address).ConfigureAwait(true)).Should().Be(PasswordChangeCode.WrongPassword);

        AuthOutcome next = await server.Auth.SignIn.LoginAsync(Username, Old, WireProtocol.Version, Address).ConfigureAwait(true);
        next.Status.Should().Be(AuthStatus.Locked);
    }

    [Fact]
    public async Task Change_Accepted_ClosesEveryOtherConnectionOfTheAccount_AndARefusedOneNone()
    {
        using Server server = await Server.StartAsync(DatabaseProvider.Sqlite).ConfigureAwait(true);
        Guid account = await server.RegisterAsync().ConfigureAwait(true);
        _ = await server.ChangeAsync(account, "wrong-one", New).ConfigureAwait(true);
        server.Disconnect.DidNotReceiveWithAnyArgs().DisconnectAccount(default, default, default!);

        _ = await server.ChangeAsync(account, Old, New).ConfigureAwait(true);

        server.Disconnect.Received(1).DisconnectAccount(account, KeptConnection, "signed_out_elsewhere");
    }

    [Theory]
    [OnEachProvider]
    public async Task RememberTokenSignIn_TokenRevokedByTheChangeButStillCached_IsRefused(DatabaseProvider provider)
    {
        using Server server = await Server.StartAsync(provider).ConfigureAwait(true);
        Guid account = await server.RegisterAsync().ConfigureAwait(true);
        Bytes32 token = (await server.Auth.RememberTokens.IssueAsync(account).ConfigureAwait(true)).Token;
        (await server.SignInWithAsync(token).ConfigureAwait(true)).Should().Be(AuthStatus.Ok, "the token is now cached");
        AccountRecord before = (await server.Database.Accounts.FindByIdAsync(account).ConfigureAwait(true))!;

        // Only the change's own transaction, as when a sign-in runs between it and the cache learning of it.
        (await server.Database.Accounts
            .TryChangePasswordAsync(account, before.PasswordVerifier, new PasswordVerifier("new")).ConfigureAwait(true)).Should().BeTrue();

        (await server.SignInWithAsync(token).ConfigureAwait(true)).Should().Be(AuthStatus.InvalidCredentials);
    }

    [Fact]
    public async Task Change_Accepted_LogsTheAccountAndNoSecret()
    {
        MailFixture.LogLines log = new();
        using Server server = await Server.StartAsync(DatabaseProvider.Sqlite, log).ConfigureAwait(true);
        Guid account = await server.RegisterAsync().ConfigureAwait(true);

        (await server.ChangeAsync(account, Old, New).ConfigureAwait(true)).Should().Be(PasswordChangeCode.Ok);

        log.All.Should().Contain(account.ToString()).And.Contain("password_changed").And.NotContain(Old).And.NotContain(New);
    }

    [Fact]
    public void Handler_TakesTheRequestOnlyEncryptedAndSignedIn()
    {
        MethodInfo handler = typeof(PasswordHandlers).GetMethod(nameof(PasswordHandlers.HandleChangePasswordAsync))!;

        handler.GetCustomAttribute<PacketPermissionAttribute>()!.Level.Should().Be(PermissionLevel.USER);
        handler.GetCustomAttribute<PacketEncryptionAttribute>()!.IsEncrypted.Should().BeTrue();
    }

    [Fact]
    public void Request_ReturnedToThePool_KeepsNoPassword()
    {
        using ChangePassword request = new() { CurrentPassword = Old, NewPassword = New };

        request.ResetForPool();

        request.CurrentPassword.Should().BeEmpty();
        request.NewPassword.Should().BeEmpty();
    }

    [Fact]
    public async Task Change_TheOwnerOfALocalWorld_HasNoPasswordToChange()
    {
        AccountRecord owner = new(Guid.NewGuid(), WorldDoor.LocalOwnerName, "LOCAL", new PasswordVerifier(string.Empty), DateTimeOffset.UnixEpoch, IsBanned: false);
        IAccountStore store = Substitute.For<IAccountStore>();
        store.FindByIdAsync(owner.Id, Arg.Any<CancellationToken>()).Returns(Task.FromResult<AccountRecord?>(owner));
        using TestAccounts accounts = new(store, door: new WorldDoor(localWorld: true), secret: new string('s', 64));
        PasswordChangeService passwords = accounts.PasswordChange(Substitute.For<IConnectionDisconnectPort>());

        (await passwords.ChangeAsync(owner.Id, KeptConnection, Old, New, "127.0.0.1").ConfigureAwait(true)).Should().Be(PasswordChangeCode.Unavailable);
    }

    [Fact]
    public async Task LoginAsync_PasswordChangedWhileItWasHashed_IsRefused()
    {
        AccountRecord before = new(Guid.NewGuid(), Username, Username.ToUpperInvariant(), new PasswordVerifier(string.Empty), DateTimeOffset.UnixEpoch, IsBanned: false);
        IAccountStore accounts = Substitute.For<IAccountStore>();
        accounts.FindByUsernameAsync(before.NormalizedUsername, Arg.Any<CancellationToken>()).Returns(Task.FromResult<AccountRecord?>(before));
        accounts.FindStoredByIdAsync(before.Id, Arg.Any<CancellationToken>()).Returns(Task.FromResult<AccountRecord?>(before with { PasswordVerifier = new PasswordVerifier("changed") }));
        using TestAccounts auth = new(accounts, Substitute.For<ICharacterStore>(), new AcceptingHasher());

        AuthOutcome outcome = await auth.SignIn.LoginAsync(Username, Old, WireProtocol.Version, clientAddress: null).ConfigureAwait(true);

        outcome.Status.Should().Be(AuthStatus.InvalidCredentials);
    }

    // Another sign-in renews the stored value while this one is being hashed (ADR-131 D5).
    [Fact]
    public async Task LoginAsync_ValueRenewedWhileItWasHashed_SignsIn()
    {
        AccountRecord before = new(Guid.NewGuid(), Username, Username.ToUpperInvariant(), new PasswordVerifier("old"), DateTimeOffset.UnixEpoch, IsBanned: false);
        IAccountStore accounts = Substitute.For<IAccountStore>();
        accounts.FindByUsernameAsync(before.NormalizedUsername, Arg.Any<CancellationToken>()).Returns(Task.FromResult<AccountRecord?>(before));
        accounts.FindStoredByIdAsync(before.Id, Arg.Any<CancellationToken>()).Returns(Task.FromResult<AccountRecord?>(before with { PasswordVerifier = new PasswordVerifier("renewed") }));
        IPasswordHasher hasher = Substitute.For<IPasswordHasher>();
        hasher.Verify(Old, Arg.Any<PasswordVerifier>()).Returns(PasswordCheck.Right);
        using TestAccounts auth = new(accounts, Substitute.For<ICharacterStore>(), hasher);

        AuthOutcome outcome = await auth.SignIn.LoginAsync(Username, Old, WireProtocol.Version, clientAddress: null).ConfigureAwait(true);

        outcome.Status.Should().Be(AuthStatus.Ok);
        hasher.Received(1).Verify(Old, new PasswordVerifier("renewed"));
    }

    // The stored value changes while the new password is being hashed: a renewal of the same password, or another password.
    [Theory]
    [OnEachProvider(Old, PasswordChangeCode.Ok, New)]
    [OnEachProvider("somebody elses", PasswordChangeCode.WrongPassword, "somebody elses")]
    public async Task Change_StoredValueChangedBetweenTheCheckAndTheWrite_AcceptsOnlyARenewal(
        DatabaseProvider provider, string landing, PasswordChangeCode expected, string opensAfterwards)
    {
        using Server server = await Server.StartAsync(provider).ConfigureAwait(true);
        Guid account = await server.RegisterAsync().ConfigureAwait(true);
        IAccountStore accounts = server.Accounts;
        PasswordVerifier before = (await accounts.FindByIdAsync(account).ConfigureAwait(true))!.PasswordVerifier;
        InterruptedHasher hasher = new(inner =>
            accounts.TryRenewPasswordAsync(account, before, inner.Hash(landing)).GetAwaiter().GetResult().Should().BeTrue());
        using TestAccounts beside = new(accounts, hasher: hasher, rememberTokens: server.Database.RememberTokens);
        PasswordChangeService passwords = beside.PasswordChange(server.Disconnect);

        (await passwords.ChangeAsync(account, KeptConnection, Old, New, clientAddress: null).ConfigureAwait(true)).Should().Be(expected);

        (await server.SignInAsync(opensAfterwards).ConfigureAwait(true)).Should().Be(AuthStatus.Ok);
    }

    [Theory]
    [OnEachProvider]
    public async Task TryChangePassword_VerifierNoLongerStored_ChangesNothing(DatabaseProvider provider)
    {
        using Server server = await Server.StartAsync(provider).ConfigureAwait(true);
        Guid account = await server.RegisterAsync().ConfigureAwait(true);
        Bytes32 token = (await server.Auth.RememberTokens.IssueAsync(account).ConfigureAwait(true)).Token;

        bool changed = await server.Database.Accounts
            .TryChangePasswordAsync(account, new PasswordVerifier("stale"), new PasswordVerifier("new")).ConfigureAwait(true);

        changed.Should().BeFalse();
        (await server.SignInWithAsync(token).ConfigureAwait(true)).Should().Be(AuthStatus.Ok);
        (await server.SignInAsync(Old).ConfigureAwait(true)).Should().Be(AuthStatus.Ok);
    }

    [Theory]
    [OnEachProvider]
    public async Task TryChangePassword_TokensCannotBeDeleted_KeepsTheOldPassword(DatabaseProvider provider)
    {
        using Server server = await Server.StartAsync(provider).ConfigureAwait(true);
        Guid account = await server.RegisterAsync().ConfigureAwait(true);
        _ = await server.Auth.RememberTokens.IssueAsync(account).ConfigureAwait(true);
        AccountRecord before = (await server.Database.Accounts.FindByIdAsync(account).ConfigureAwait(true))!;
        await server.Database.BreakAsync("remember_tokens", "DELETE").ConfigureAwait(true);

        Func<Task> change = () => server.Database.Accounts.TryChangePasswordAsync(account, before.PasswordVerifier, new PasswordVerifier("new"));

        await change.Should().ThrowAsync<Exception>().ConfigureAwait(true);
        AccountRecord after = (await server.Database.Accounts.FindByIdAsync(account).ConfigureAwait(true))!;
        after.PasswordVerifier.Should().Be(before.PasswordVerifier, "the password and the tokens are one operation");
    }

    /// <summary>Accepts the verifier the account had when the sign-in began, and no other.</summary>
    private sealed class AcceptingHasher : IPasswordHasher
    {
        public PasswordVerifier Hash(string password) => new(string.Empty);

        public PasswordCheck Verify(string password, PasswordVerifier verifier) =>
            verifier.Stored.Length == 0 ? PasswordCheck.Right : PasswordCheck.Wrong;
    }

    /// <summary>The real hasher; something else happens just before it makes its first verifier.</summary>
    private sealed class InterruptedHasher(Action<IPasswordHasher> meanwhile) : IPasswordHasher
    {
        private readonly Pbkdf2PasswordHasher _inner = new();
        private Action<IPasswordHasher>? _meanwhile = meanwhile;

        public PasswordVerifier Hash(string password)
        {
            Interlocked.Exchange(ref _meanwhile, null)?.Invoke(_inner);
            return _inner.Hash(password);
        }

        public PasswordCheck Verify(string password, PasswordVerifier verifier) => _inner.Verify(password, verifier);
    }

    private sealed class Server : IDisposable
    {
        private readonly PersistenceStores _stores;

        private Server(TestDatabase database, PersistenceStores stores, MailFixture.LogLines? log)
        {
            this.Database = database;
            _stores = stores;
            this.Auth = new TestAccounts(
                stores.Accounts,
                stores.Characters,
                new Pbkdf2PasswordHasher(),
                this.Time,
                rememberTokens: stores.RememberTokens);
            this.Passwords = this.Auth.PasswordChange(this.Disconnect, log);
        }

        public TestDatabase Database { get; }

        /// <summary>The account store the server itself runs on, cache included.</summary>
        public IAccountStore Accounts => _stores.Accounts;

        public ManualClock Time { get; } = new(new DateTimeOffset(2026, 12, 24, 12, 0, 0, TimeSpan.Zero));

        public TestAccounts Auth { get; }

        public PasswordChangeService Passwords { get; }

        public IConnectionDisconnectPort Disconnect { get; } = Substitute.For<IConnectionDisconnectPort>();

        public static async Task<Server> StartAsync(DatabaseProvider provider, MailFixture.LogLines? log = null)
        {
            TestDatabase database = TestDatabase.Create(provider);
            return new Server(database, await database.OpenWithSchemaAsync().ConfigureAwait(true), log);
        }

        public async Task<Guid> RegisterAsync()
        {
            AuthOutcome registered = await this.Auth.Registration.RegisterAsync(Username, Old, WireProtocol.Version, clientAddress: null).ConfigureAwait(true);
            registered.Status.Should().Be(AuthStatus.Ok);
            return registered.AccountId;
        }

        public Task<PasswordChangeCode> ChangeAsync(Guid account, string current, string next, string? address = null) =>
            this.Passwords.ChangeAsync(account, KeptConnection, current, next, address);

        public async Task<AuthStatus> SignInAsync(string password) =>
            (await this.Auth.SignIn.LoginAsync(Username, password, WireProtocol.Version, clientAddress: null).ConfigureAwait(true)).Status;

        public async Task<AuthStatus> SignInWithAsync(Bytes32 token) =>
            (await this.Auth.SignIn.LoginWithRememberTokenAsync(token, WireProtocol.Version).ConfigureAwait(true)).Status;

        public void Dispose()
        {
            this.Auth.Dispose();
            _stores.Dispose();
            this.Database.Dispose();
        }
    }
}

// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading.Tasks;
using Carbon.Abstractions.Identity;
using Carbon.Abstractions.Persistence;
using Carbon.Contracts.Common.Wire;
using Carbon.Contracts.Identity.SignIn;
using Carbon.Infrastructure.Persistence;
using Carbon.Infrastructure.Persistence.Caching;
using Carbon.Infrastructure.Security;
using FluentAssertions;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Internal;
using Nalix.Abstractions.Primitives;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>An account is in the cache once, and a sign-in answers for the row that is stored (ADR-131 D6).</summary>
public sealed class AccountCacheTests
{
    private const string Username = "cached";
    private const string Password = "correct horse";

    // The name entry is used every eight minutes, so it never expires, while the entry by id, unused, does after ten.
    [Theory]
    [OnEachProvider(true)]
    [OnEachProvider(false)]
    public async Task FindByUsername_ChangedAfterUseByNameBeyondTheCacheTime_SeesTheChange(DatabaseProvider provider, bool ban)
    {
        using Server server = await Server.StartAsync(provider).ConfigureAwait(true);
        _ = await server.Cached.FindByUsernameAsync(server.Name).ConfigureAwait(true);
        for (int i = 0; i < 2; i++)
        {
            server.Clock.Advance(TimeSpan.FromMinutes(8));
            _ = await server.Cached.FindByUsernameAsync(server.Name).ConfigureAwait(true);
        }

        bool changed = ban
            ? await server.Cached.SetBannedAsync(server.Account, isBanned: true).ConfigureAwait(true)
            : await server.Cached.SetRoleAsync(server.Account, "moderator").ConfigureAwait(true);
        changed.Should().BeTrue();

        AccountRecord seen = (await server.Cached.FindByUsernameAsync(server.Name).ConfigureAwait(true))!;
        seen.IsBanned.Should().Be(ban);
        seen.RoleId.Should().Be(ban ? "player" : "moderator");
    }

    [Theory]
    [OnEachProvider]
    public async Task Login_BannedBehindTheCache_IsRefused(DatabaseProvider provider)
    {
        using Server server = await Server.StartAsync(provider).ConfigureAwait(true);
        Bytes32 token = (await server.Auth.RememberTokens.IssueAsync(server.Account).ConfigureAwait(true)).Token;
        (await server.SignInAsync().ConfigureAwait(true)).Status.Should().Be(AuthStatus.Ok);

        _ = await server.Database.Accounts.SetBannedAsync(server.Account, isBanned: true).ConfigureAwait(true);

        (await server.SignInAsync().ConfigureAwait(true)).Status.Should().Be(AuthStatus.Locked);
        (await server.Auth.SignIn.LoginWithRememberTokenAsync(token, WireProtocol.Version).ConfigureAwait(true)).Status.Should().Be(AuthStatus.Locked);
    }

    [Theory]
    [OnEachProvider]
    public async Task Login_RoleChangedBehindTheCache_AnswersTheStoredRole(DatabaseProvider provider)
    {
        using Server server = await Server.StartAsync(provider).ConfigureAwait(true);
        Bytes32 token = (await server.Auth.RememberTokens.IssueAsync(server.Account).ConfigureAwait(true)).Token;
        (await server.SignInAsync().ConfigureAwait(true)).RoleId.Should().Be("player");

        _ = await server.Database.Accounts.SetRoleAsync(server.Account, "moderator").ConfigureAwait(true);

        (await server.SignInAsync().ConfigureAwait(true)).RoleId.Should().Be("moderator");
        (await server.Auth.SignIn.LoginWithRememberTokenAsync(token, WireProtocol.Version).ConfigureAwait(true)).RoleId.Should().Be("moderator");
        (await server.Cached.FindByUsernameAsync(server.Name).ConfigureAwait(true))!.RoleId.Should().Be("moderator", "the stale entry was dropped");
    }

    private sealed class Server : IDisposable
    {
        private readonly PersistenceStores _stores;
        private readonly MemoryCache _memory;

        private Server(TestDatabase database, PersistenceStores stores)
        {
            this.Database = database;
            _stores = stores;
            _memory = new MemoryCache(new MemoryCacheOptions { SizeLimit = 100, Clock = this.Clock });
            this.Cached = new CachedAccountStore(database.Accounts, _memory);
            this.Auth = new TestAccounts(this.Cached, database.Characters, new Pbkdf2PasswordHasher(), rememberTokens: database.RememberTokens);
        }

        public TestDatabase Database { get; }

        public ManualCacheClock Clock { get; } = new();

        public CachedAccountStore Cached { get; }

        public TestAccounts Auth { get; }

        public Guid Account { get; private set; }

        public string Name { get; } = Username.ToUpperInvariant();

        public static async Task<Server> StartAsync(DatabaseProvider provider)
        {
            TestDatabase database = TestDatabase.Create(provider);
            Server server = new(database, await database.OpenWithSchemaAsync().ConfigureAwait(true));
            AuthOutcome registered = await server.Auth.Registration.RegisterAsync(Username, Password, WireProtocol.Version, clientAddress: null).ConfigureAwait(true);
            registered.Status.Should().Be(AuthStatus.Ok);
            server.Account = registered.AccountId;
            return server;
        }

        public Task<AuthOutcome> SignInAsync() => this.Auth.SignIn.LoginAsync(Username, Password, WireProtocol.Version, clientAddress: null);

        public void Dispose()
        {
            this.Auth.Dispose();
            _memory.Dispose();
            _stores.Dispose();
            this.Database.Dispose();
        }
    }

    private sealed class ManualCacheClock : ISystemClock
    {
        public DateTimeOffset UtcNow { get; private set; } = new(2026, 12, 25, 12, 0, 0, TimeSpan.Zero);

        public void Advance(TimeSpan by) => this.UtcNow += by;
    }
}

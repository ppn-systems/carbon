// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Buffers.Binary;
using System.Threading.Tasks;
using Carbon.Infrastructure.Persistence;
using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.Identity;
using Carbon.Application.Identity;
using Carbon.Contracts.Common.Wire;
using Carbon.Contracts.Identity.SignIn;
using Carbon.Infrastructure.Security;
using FluentAssertions;
using Nalix.Codec.Security.Hashing;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>
/// The stored verifier end to end (ADR-131): register, then sign in through <see cref="AccountSignIn"/> on a real account
/// store, with the stored value tampered with directly.
/// </summary>
public sealed class PasswordVerifierStorageTests
{
    private const string Password = "correct horse";

    [Theory]
    [OnEachProvider]
    public async Task Login_RightAndWrongPassword_AreToldApart(DatabaseProvider provider)
    {
        using Server server = await Server.StartAsync(provider).ConfigureAwait(true);
        Guid id = await server.RegisterAsync("ana").ConfigureAwait(true);

        AuthOutcome wrong = await server.SignInAsync("ana", "correct horsf").ConfigureAwait(true);
        AuthOutcome right = await server.SignInAsync("ana", Password).ConfigureAwait(true);

        wrong.Status.Should().Be(AuthStatus.InvalidCredentials);
        right.Status.Should().Be(AuthStatus.Ok);
        right.AccountId.Should().Be(id);
    }

    [Theory]
    [OnEachProvider]
    public async Task Register_SamePasswordTwice_StoresDifferentValuesWithTheCount(DatabaseProvider provider)
    {
        using Server server = await Server.StartAsync(provider).ConfigureAwait(true);
        _ = await server.RegisterAsync("dee").ConfigureAwait(true);
        _ = await server.RegisterAsync("eli").ConfigureAwait(true);

        string first = await server.ReadStoredAsync("dee").ConfigureAwait(true);
        string second = await server.ReadStoredAsync("eli").ConfigureAwait(true);

        first.Should().NotBe(second, "each account gets its own random salt");
        BinaryPrimitives.ReadInt32LittleEndian(Convert.FromBase64String(first).AsSpan(1)).Should().Be(Pbkdf2.Iterations);
    }

    [Theory]
    [OnEachProvider("")]
    [OnEachProvider("not base64 at all!")]
    [OnEachProvider("$2a$12$R9h/cIPz0gi.URNNX3kh2OPST9/PgBkqquzi.Ss7KIUgO2t0jWMUW")]
    [OnEachProvider("shortened")]
    [OnEachProvider("flipped")]
    public async Task Login_DamagedStoredValue_IsRefusedNotThrown(DatabaseProvider provider, string damage)
    {
        using Server server = await Server.StartAsync(provider).ConfigureAwait(true);
        _ = await server.RegisterAsync("gus").ConfigureAwait(true);
        string stored = await server.ReadStoredAsync("gus").ConfigureAwait(true);
        byte[] bytes = Convert.FromBase64String(stored);
        bytes[^1] ^= 0x01;
        await server.WriteStoredAsync("gus", damage switch
        {
            "shortened" => stored[..^4],
            "flipped" => Convert.ToBase64String(bytes),
            _ => damage,
        }).ConfigureAwait(true);

        AuthOutcome login = await server.SignInAsync("gus", Password).ConfigureAwait(true);

        login.Status.Should().Be(AuthStatus.InvalidCredentials, "a damaged stored value fails the sign-in instead of crashing it");
    }

    private sealed class Server : IDisposable
    {
        private readonly TestDatabase _database;
        private readonly PersistenceStores _stores;

        private Server(TestDatabase database, PersistenceStores stores)
        {
            _database = database;
            _stores = stores;
            this.Auth = new TestAccounts(database.Accounts, database.Characters, new Pbkdf2PasswordHasher());
        }

        public TestAccounts Auth { get; }

        public static async Task<Server> StartAsync(DatabaseProvider provider)
        {
            TestDatabase database = TestDatabase.Create(provider);
            return new Server(database, await database.OpenWithSchemaAsync().ConfigureAwait(true));
        }

        public async Task<Guid> RegisterAsync(string username)
        {
            AuthOutcome registered = await this.Auth.Registration.RegisterAsync(username, Password, WireProtocol.Version, clientAddress: null).ConfigureAwait(true);
            registered.Status.Should().Be(AuthStatus.Ok);
            return registered.AccountId;
        }

        public Task<AuthOutcome> SignInAsync(string username, string password) =>
            this.Auth.SignIn.LoginAsync(username, password, WireProtocol.Version, clientAddress: null);

        public async Task<string> ReadStoredAsync(string username) =>
            (string)(await _database.ValueAsync($"SELECT password_verifier FROM accounts WHERE username = '{username}'").ConfigureAwait(true))!;

        public Task WriteStoredAsync(string username, string value) =>
            _database.ExecuteAsync($"UPDATE accounts SET password_verifier = '{value}' WHERE username = '{username}'");

        public void Dispose()
        {
            this.Auth.Dispose();
            _stores.Dispose();
            _database.Dispose();
        }
    }
}

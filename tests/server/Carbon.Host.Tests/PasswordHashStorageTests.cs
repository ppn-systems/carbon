// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading.Tasks;
using Carbon.Infrastructure.Persistence;
using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.Identity;
using Carbon.Application.Identity;
using Carbon.Contracts.Common;
using Carbon.Contracts.Identity;
using Carbon.Infrastructure.Security;
using FluentAssertions;
using Nalix.Codec.Security.Hashing;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>
/// The stored PBKDF2 password hash end to end: register, then sign in through <see cref="AuthService"/> on a real
/// SQLite account store, with the stored blob tampered with directly. Written against the byte[] hash, before it became
/// a <c>Bytes32</c>, and kept unchanged across that change.
/// </summary>
public sealed class PasswordHashStorageTests
{
    private const string Password = "correct horse";

    [Theory]
    [OnEachProvider]
    public async Task Login_RightPassword_SignsIn(DatabaseProvider provider)
    {
        using Server server = await Server.StartAsync(provider).ConfigureAwait(true);
        Guid id = await server.RegisterAsync("ana").ConfigureAwait(true);

        AuthOutcome login = await server.Auth.LoginAsync("ana", Password, WireProtocol.Version, clientAddress: null).ConfigureAwait(true);

        login.Status.Should().Be(AuthStatus.Ok);
        login.AccountId.Should().Be(id);
    }

    [Theory]
    [OnEachProvider]
    public async Task Login_WrongPassword_IsRejected(DatabaseProvider provider)
    {
        using Server server = await Server.StartAsync(provider).ConfigureAwait(true);
        _ = await server.RegisterAsync("ben").ConfigureAwait(true);

        AuthOutcome login = await server.Auth.LoginAsync("ben", "correct horsf", WireProtocol.Version, clientAddress: null).ConfigureAwait(true);

        login.Status.Should().Be(AuthStatus.InvalidCredentials);
    }

    [Theory]
    [OnEachProvider]
    public async Task Register_StoresA32ByteHashAndA32ByteSaltAsBlobs(DatabaseProvider provider)
    {
        using Server server = await Server.StartAsync(provider).ConfigureAwait(true);
        _ = await server.RegisterAsync("cai").ConfigureAwait(true);

        (byte[] hash, byte[] salt) = await server.ReadStoredAsync("cai").ConfigureAwait(true);

        hash.Should().HaveCount(Pbkdf2.KeySize, "Nalix PBKDF2 derives a 32-byte key");
        salt.Should().HaveCount(Pbkdf2.SaltSize);
    }

    [Theory]
    [OnEachProvider]
    public async Task Register_SamePasswordTwice_StoresDifferentHashes(DatabaseProvider provider)
    {
        using Server server = await Server.StartAsync(provider).ConfigureAwait(true);
        _ = await server.RegisterAsync("dee").ConfigureAwait(true);
        _ = await server.RegisterAsync("eli").ConfigureAwait(true);

        (byte[] first, _) = await server.ReadStoredAsync("dee").ConfigureAwait(true);
        (byte[] second, _) = await server.ReadStoredAsync("eli").ConfigureAwait(true);

        first.Should().NotEqual(second, "each account gets its own random salt");
    }

    [Theory]
    [OnEachProvider]
    public async Task Login_StoredHashOneByteWrongSameLength_IsRejected(DatabaseProvider provider)
    {
        using Server server = await Server.StartAsync(provider).ConfigureAwait(true);
        _ = await server.RegisterAsync("fay").ConfigureAwait(true);
        (byte[] hash, _) = await server.ReadStoredAsync("fay").ConfigureAwait(true);
        hash[17] ^= 0x01;
        await server.WriteStoredHashAsync("fay", hash).ConfigureAwait(true);

        AuthOutcome login = await server.Auth.LoginAsync("fay", Password, WireProtocol.Version, clientAddress: null).ConfigureAwait(true);

        login.Status.Should().Be(AuthStatus.InvalidCredentials, "a hash that differs in one bit must not verify");
    }

    [Theory]
    [OnEachProvider(31)]
    [OnEachProvider(0)]
    [OnEachProvider(64)]
    public async Task Login_StoredHashOfTheWrongLength_IsRejectedNotThrown(DatabaseProvider provider, int length)
    {
        using Server server = await Server.StartAsync(provider).ConfigureAwait(true);
        _ = await server.RegisterAsync("gus").ConfigureAwait(true);
        (byte[] hash, _) = await server.ReadStoredAsync("gus").ConfigureAwait(true);
        byte[] damaged = new byte[length];
        hash.AsSpan(0, Math.Min(length, hash.Length)).CopyTo(damaged);
        await server.WriteStoredHashAsync("gus", damaged).ConfigureAwait(true);

        AuthOutcome login = await server.Auth.LoginAsync("gus", Password, WireProtocol.Version, clientAddress: null).ConfigureAwait(true);

        login.Status.Should().Be(AuthStatus.InvalidCredentials, "a damaged stored hash fails the sign-in instead of crashing it");
    }

    private sealed class Server : IDisposable
    {
        private readonly TestDatabase _database;
        private readonly PersistenceStores _stores;

        private Server(TestDatabase database, PersistenceStores stores)
        {
            _database = database;
            _stores = stores;
            this.Auth = new AuthService(database.Accounts, database.Characters, new Pbkdf2PasswordHasher(1_000));
        }

        public AuthService Auth { get; }

        public static async Task<Server> StartAsync(DatabaseProvider provider)
        {
            TestDatabase database = TestDatabase.Create(provider);
            return new Server(database, await database.OpenWithSchemaAsync().ConfigureAwait(true));
        }

        public async Task<Guid> RegisterAsync(string username)
        {
            AuthOutcome registered = await this.Auth.RegisterAsync(username, Password, WireProtocol.Version, clientAddress: null).ConfigureAwait(true);
            registered.Status.Should().Be(AuthStatus.Ok);
            return registered.AccountId;
        }

        public async Task<(byte[] Hash, byte[] Salt)> ReadStoredAsync(string username)
        {
            object? hash = await _database.ValueAsync($"SELECT password_hash FROM accounts WHERE username = '{username}'").ConfigureAwait(true);
            object? salt = await _database.ValueAsync($"SELECT password_salt FROM accounts WHERE username = '{username}'").ConfigureAwait(true);
            return ((byte[])hash!, (byte[])salt!);
        }

        public Task WriteStoredHashAsync(string username, byte[] hash) =>
            _database.ExecuteAsync($"UPDATE accounts SET password_hash = {_database.Blob(hash)} WHERE username = '{username}'");

        public void Dispose()
        {
            this.Auth.Dispose();
            _stores.Dispose();
            _database.Dispose();
        }
    }
}

// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Buffers.Binary;
using System.Threading.Tasks;
using Carbon.Abstractions.Identity;
using Carbon.Application.Identity;
using Carbon.Contracts.Common.Wire;
using Carbon.Contracts.Identity.SignIn;
using Carbon.Host.Security;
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

    [Fact]
    public async Task Login_RightAndWrongPassword_AreToldApart()
    {
        using Server server = Server.Start();
        Guid id = await server.RegisterAsync("ana").ConfigureAwait(true);

        AuthOutcome wrong = await server.SignInAsync("ana", "correct horsf").ConfigureAwait(true);
        AuthOutcome right = await server.SignInAsync("ana", Password).ConfigureAwait(true);

        wrong.Status.Should().Be(AuthStatus.InvalidCredentials);
        right.Status.Should().Be(AuthStatus.Ok);
        right.AccountId.Should().Be(id);
    }

    [Fact]
    public async Task Register_SamePasswordTwice_StoresDifferentValuesWithTheCount()
    {
        using Server server = Server.Start();
        _ = await server.RegisterAsync("dee").ConfigureAwait(true);
        _ = await server.RegisterAsync("eli").ConfigureAwait(true);

        string first = await server.ReadStoredAsync("dee").ConfigureAwait(true);
        string second = await server.ReadStoredAsync("eli").ConfigureAwait(true);

        first.Should().NotBe(second, "each account gets its own random salt");
        BinaryPrimitives.ReadInt32LittleEndian(Convert.FromBase64String(first).AsSpan(1)).Should().Be(Pbkdf2.Iterations);
    }

    [Theory]
    [InlineData("")]
    [InlineData("not base64 at all!")]
    [InlineData("$2a$12$R9h/cIPz0gi.URNNX3kh2OPST9/PgBkqquzi.Ss7KIUgO2t0jWMUW")]
    [InlineData("shortened")]
    [InlineData("flipped")]
    public async Task Login_DamagedStoredValue_IsRefusedNotThrown(string damage)
    {
        using Server server = Server.Start();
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
        private readonly CarbonDatabase _stores;

        private Server(TestDatabase database, CarbonDatabase stores)
        {
            _database = database;
            _stores = stores;
            this.Auth = new TestAccounts(database.Accounts, database.Characters, new Pbkdf2PasswordHasher());
        }

        public TestAccounts Auth { get; }

        public static Server Start()
        {
            TestDatabase database = TestDatabase.CreateInMemory();
            return new Server(database, database.Open());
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
            (await _stores.Accounts.FindByUsernameAsync(username.ToUpperInvariant()).ConfigureAwait(true))!.PasswordVerifier.Stored;

        public Task WriteStoredAsync(string username, string value) =>
            _stores.WriteAsync("accounts", "UPDATE", (username.ToUpperInvariant(), value), static (tx, state) =>
            {
                Nalix.Database.TableSet<Guid, Carbon.Application.Data.Tables.Identity.Account> table =
                    tx.Table<Guid, Carbon.Application.Data.Tables.Identity.Account>();
                if (table.TryFindByUniqueIndex(
                    Carbon.Application.Data.Tables.Identity.Account.IndexByNormalizedUsername,
                    state.Item1,
                    out Carbon.Application.Data.Tables.Identity.Account row))
                {
                    row.PasswordVerifier = state.value;
                    _ = table.Update(row);
                }
            });

        public void Dispose()
        {
            this.Auth.Dispose();
            _stores.Dispose();
            _database.Dispose();
        }
    }
}

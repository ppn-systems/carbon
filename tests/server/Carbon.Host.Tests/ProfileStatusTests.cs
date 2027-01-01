// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Identity;
using Carbon.Application.Identity.Guests;
using Carbon.Contracts.Common.Wire;
using Carbon.Contracts.Identity.Profiles;
using Carbon.Contracts.Identity.SignIn;
using Carbon.Progression.Races;
using Carbon.Runtime.Security;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>
/// Pre-authentication profile probing and 2+ char unified username rules (ADR-075).
/// </summary>
public sealed class ProfileStatusTests : IDisposable
{
    private readonly string _dbPath = Path.Combine(Path.GetTempPath(), $"carbon-profile-status-{Guid.NewGuid():N}.db");
    private readonly CarbonDatabase _factory;
    private readonly AccountStore _accounts;
    private readonly CharacterStore _characters;

    public ProfileStatusTests()
    {
        _factory = CarbonDatabase.CreateInMemory();
        _accounts = _factory.Accounts;
        _characters = _factory.Characters;
    }

    public void Dispose()
    {
        _factory.Dispose();
        if (File.Exists(_dbPath))
        {
            File.Delete(_dbPath);
        }
    }

    [Fact]
    public async Task CheckProfileStatusAsync_DistinguishesAvailableRegisteredOnlineAndNameTaken()
    {
        using TestAccounts auth = this.CreateAuth();

        ProfileAvailability fresh = await auth
            .Registration.CheckProfileStatusAsync("kestrel", WireProtocol.Version, "127.0.0.1", _ => false)
            .ConfigureAwait(true);
        fresh.Should().Be(ProfileAvailability.Available);

        AuthOutcome registered = await auth
            .Registration.RegisterAsync("kestrel", "secret-pass", WireProtocol.Version, clientAddress: null)
            .ConfigureAwait(true);
        registered.Status.Should().Be(AuthStatus.Ok);

        ProfileAvailability offline = await auth
            .Registration.CheckProfileStatusAsync("kestrel", WireProtocol.Version, "127.0.0.1", _ => false)
            .ConfigureAwait(true);
        offline.Should().Be(ProfileAvailability.Registered);

        ProfileAvailability online = await auth
            .Registration.CheckProfileStatusAsync("kestrel", WireProtocol.Version, "127.0.0.1", id => id == registered.AccountId)
            .ConfigureAwait(true);
        online.Should().Be(ProfileAvailability.Online);

        AuthOutcome other = await auth
            .Registration.RegisterAsync("altaccount", "secret-pass", WireProtocol.Version, clientAddress: null)
            .ConfigureAwait(true);
        other.Status.Should().Be(AuthStatus.Ok);
        CharacterCreateOutcome hero = await auth
            .Characters.CreateCharacterAsync(other.AccountId, "solstice", TestLooks.Human, 0f, 0f)
            .ConfigureAwait(true);
        hero.Succeeded.Should().BeTrue();

        ProfileAvailability claimed = await auth
            .Registration.CheckProfileStatusAsync("solstice", WireProtocol.Version, "127.0.0.1", _ => false)
            .ConfigureAwait(true);
        claimed.Should().Be(ProfileAvailability.NameTaken);
    }

    [Fact]
    public async Task CheckProfileStatusAsync_EnforcesValidationProtocolAndBans()
    {
        using TestAccounts auth = this.CreateAuth();

        (await auth.Registration.CheckProfileStatusAsync("a", WireProtocol.Version, "127.0.0.1", _ => false).ConfigureAwait(true))
            .Should().Be(ProfileAvailability.InvalidName);
        (await auth.Registration.CheckProfileStatusAsync("BadName", WireProtocol.Version, "127.0.0.1", _ => false).ConfigureAwait(true))
            .Should().Be(ProfileAvailability.InvalidName);
        (await auth.Registration.CheckProfileStatusAsync("kestrel", WireProtocol.Version + 1, "127.0.0.1", _ => false).ConfigureAwait(true))
            .Should().Be(ProfileAvailability.ProtocolMismatch);

        AuthOutcome bannedAcc = await auth.Registration.RegisterAsync("banned1", "secret-pass", WireProtocol.Version, clientAddress: null).ConfigureAwait(true);
        (await _accounts.SetBannedAsync(bannedAcc.AccountId, true, CancellationToken.None).ConfigureAwait(true)).Should().BeTrue();

        (await auth.Registration.CheckProfileStatusAsync("banned1", WireProtocol.Version, "127.0.0.1", _ => false).ConfigureAwait(true))
            .Should().Be(ProfileAvailability.Locked);
    }

    [Fact]
    public async Task RegisterAsync_AcceptsTwoCharacterUnifiedProfileName()
    {
        using TestAccounts auth = this.CreateAuth();

        AuthOutcome outcome = await auth.Registration.RegisterAsync("bo", "secret-pass", WireProtocol.Version, clientAddress: null).ConfigureAwait(true);

        outcome.Status.Should().Be(AuthStatus.Ok);
    }

    [Fact]
    public async Task CheckProfileStatusAsync_WhenSingleplayerEnabled_ReturnsLocked()
    {
        using TestAccounts singleplayer = new(
            _accounts,
            _characters,
            new Pbkdf2PasswordHasher(),
            races: RaceCatalog.LoadShippedDefaults,
            door: new WorldDoor(localWorld: true),
            secret: "solo");

        ProfileAvailability status = await singleplayer
            .Registration.CheckProfileStatusAsync("kestrel", WireProtocol.Version, "127.0.0.1", _ => false)
            .ConfigureAwait(true);

        status.Should().Be(ProfileAvailability.Locked);
    }

    private TestAccounts CreateAuth() =>
        new(_accounts, _characters, new Pbkdf2PasswordHasher(), races: RaceCatalog.LoadShippedDefaults);
}

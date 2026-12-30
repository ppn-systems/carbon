// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Carbon.Abstractions.Identity;
using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.World;
using Carbon.Application.World;
using Carbon.Application.World.Core;
using Carbon.Contracts.Common;
using Carbon.Contracts.Common.Wire;
using Carbon.Contracts.Entities.Presence;
using Carbon.Contracts.Identity.Characters;
using Carbon.Contracts.Identity.SignIn;
using Carbon.Economy;
using Carbon.Infrastructure.Persistence.Schema;
using Carbon.Infrastructure.Persistence.Sql;
using Carbon.Infrastructure.Persistence.Sqlite;
using Carbon.Infrastructure.Security;
using Carbon.Progression.Races;
using Carbon.Survival.Config;
using Carbon.Survival.Food;
using FluentAssertions;
using Microsoft.Data.Sqlite;
using Xunit;
using Carbon.Abstractions.World.Snapshots;
using Carbon.Testing;

namespace Carbon.Host.Tests;

/// <summary>
/// Structured character looks on the server (ADR-042): validation on create,
/// storage, replication, and a race that exists only in config.
/// </summary>
public sealed class CharacterLookTests : IDisposable
{
    /// <summary>A race no code knows: only this config defines it. Two bodies, one palette and one part option, +30 HP.</summary>
    private const string TestRaceJson = """
        {"schemaVersion":1,"races":[
          {"id":1,"code":"human","nameKey":"race.human",
           "bodies":[{"id":0,"code":"male","nameKey":"race.body.male","rig":"characters/base_hero.cvg.json"}],
           "options":[{"code":"skin_tone","nameKey":"appearance.skin","role":"skin","choices":[{"nameKey":"appearance.skin.fair","colors":["#F5C6A5","#D49B78"]}]}]},
          {"id":4242,"code":"test_kin","nameKey":"race.test_kin",
           "bodies":[{"id":0,"code":"broad","nameKey":"race.body.broad","rig":"characters/base_hero.cvg.json"},
                     {"id":5,"code":"slim","nameKey":"race.body.slim","rig":"characters/test_kin_slim.cvg.json"}],
           "options":[{"code":"scales","nameKey":"appearance.scales","role":"skin","choices":[
                        {"nameKey":"appearance.scales.jade","colors":["#2F855A","#22543D"]},
                        {"nameKey":"appearance.scales.ember","colors":["#C05621","#7B341E"]}]},
                      {"code":"crest","nameKey":"appearance.crest","role":"hair","choices":[
                        {"nameKey":"appearance.crest.none","part":"crest_none"},
                        {"nameKey":"appearance.crest.fan","part":"crest_fan"},
                        {"nameKey":"appearance.crest.spike","part":"crest_spike"}]}],
           "statModifiers":{"maxHealth":30}}]}
        """;

    private readonly string _dbPath = Path.Combine(Path.GetTempPath(), $"carbon-look-{Guid.NewGuid():N}.db");
    private readonly SqliteConnectionFactory _factory;
    private readonly SqlCharacterStore _characters;

    public CharacterLookTests()
    {
        _factory = new SqliteConnectionFactory($"Data Source={_dbPath}");
        new DatabaseSchema(_factory).EnsureAsync().GetAwaiter().GetResult();
        _characters = new SqlCharacterStore(new SqliteDatabase(_factory));
    }

    [Fact]
    public async Task SaveBatch_ProgressedCharacter_UpdatesPowerAndAppearance()
    {
        CharacterLook look = new(1, 0, [1, 3, 0, 2]);
        CharacterRecord hero = Character(await this.AccountAsync("keeper").ConfigureAwait(true), "Keeper", look);
        (await _characters.TryCreateAsync(hero).ConfigureAwait(true)).Should().BeTrue();

        CharacterLook updatedLook = new(1, 0, [0, 2, 1, 0]);
        await _characters.SaveBatchAsync([hero with { Power = 9_000UL, Look = updatedLook }]).ConfigureAwait(true);

        CharacterRecord stored = (await _characters.FindByIdAsync(hero.Id).ConfigureAwait(true))!;
        stored.Power.Should().Be(9_000UL);
        stored.Look.Should().Be(updatedLook, "SaveBatch persists appearance changes for title-screen skin sync (ADR-074)");
    }

    [Theory]
    [InlineData((ushort)0, (byte)0, new byte[] { 0, 0, 0, 0 })]
    [InlineData((ushort)77, (byte)0, new byte[] { 0, 0, 0, 0 })]
    [InlineData((ushort)1, (byte)2, new byte[] { 0, 0, 0, 0 })]
    [InlineData((ushort)1, (byte)0, new byte[] { 0, 0, 0 })]
    [InlineData((ushort)1, (byte)0, new byte[] { 0, 0, 0, 4 })]
    public async Task CreateCharacterAsync_LookNotInRacesJson_IsRejectedAndNothingIsStored(ushort raceId, byte bodyType, byte[] options)
    {
        using TestAccounts auth = this.CreateAuth(RaceCatalog.LoadShippedDefaults());
        Guid account = await RegisterAsync(auth, "looker").ConfigureAwait(true);

        CharacterCreateOutcome result = await auth.Characters.CreateCharacterAsync(account, "badlook", new CharacterLook(raceId, bodyType, options), 0f, 0f).ConfigureAwait(true);

        result.Succeeded.Should().BeFalse();
        result.FailureReason.Should().Be("invalid_look");
        (await _characters.ListByAccountAsync(account).ConfigureAwait(true)).Should().BeEmpty();
    }

    [Theory]
    [InlineData("Hero")]
    [InlineData("hero_1")]
    [InlineData("hero 1")]
    [InlineData(" hero")]
    [InlineData("hero ")]
    [InlineData("hùng")]
    [InlineData("a")]
    [InlineData("abcdefghijklmnopqrstu")]
    public async Task CreateCharacterAsync_InvalidCharacterName_IsRejectedWithInvalidName(string badName)
    {
        using TestAccounts auth = this.CreateAuth(RaceCatalog.LoadShippedDefaults());
        Guid account = await RegisterAsync(auth, "namer").ConfigureAwait(true);

        CharacterCreateOutcome result = await auth.Characters.CreateCharacterAsync(account, badName, TestLooks.Human, 0f, 0f).ConfigureAwait(true);

        result.Succeeded.Should().BeFalse();
        result.FailureReason.Should().Be("invalid_name");
        (await _characters.ListByAccountAsync(account).ConfigureAwait(true)).Should().BeEmpty();
    }

    [Fact]
    public async Task ConfigOnlyRace_CreateStoreEnterAndReplicate_WorksWithoutCodeChanges()
    {
        RaceCatalog races = RaceCompiler.LoadFromJson(TestRaceJson);
        using TestAccounts auth = this.CreateAuth(races);
        Guid accountKin = await RegisterAsync(auth, "kinfolk").ConfigureAwait(true);
        Guid accountPlain = await RegisterAsync(auth, "plainfolk").ConfigureAwait(true);
        CharacterLook kin = new(4242, 5, [1, 2]);
        CharacterLook human = new(1, 0, [0]);

        CharacterCreateOutcome created = await auth.Characters.CreateCharacterAsync(accountKin, "kinling", kin, 0f, 0f).ConfigureAwait(true);
        CharacterCreateOutcome plain = await auth.Characters.CreateCharacterAsync(accountPlain, "plainly", human, 0f, 0f).ConfigureAwait(true);

        created.Succeeded.Should().BeTrue("race 4242 is defined by config alone");
        plain.Succeeded.Should().BeTrue();
        created.Character!.MaxHealth.Should().Be(plain.Character!.MaxHealth + 30f, "the race's statModifiers apply from creation");
        CharacterRecord storedKin = (await _characters.FindByIdAsync(created.Character.Id).ConfigureAwait(true))!;
        storedKin.Look.Should().Be(kin, "the look round-trips through the database");

        RecordingOutboundSink sink = new();
        AuthoritativeWorld world = await this.CreateWorldAsync(sink, races).ConfigureAwait(true);
        EnterWorldOutcome enteredKin = world.TryEnterWorld(41UL, storedKin);
        EnterWorldOutcome enteredHuman = world.TryEnterWorld(42UL, (await _characters.FindByIdAsync(plain.Character.Id).ConfigureAwait(true))!);
        world.StepFixedTick();

        enteredKin.Status.Should().Be(OpStatus.Ok);
        enteredKin.Look.Should().Be(kin, "SelectCharacterReply carries the stored look");
        enteredKin.MaxHealth.Should().Be(enteredHuman.MaxHealth + 30f, "the world applies the race's stat changes too");
        EntitySpawnSnapshot seen = sink.Spawns.First(s => s.ConnectionId == 42UL && s.Snapshot.NetworkId == enteredKin.PlayerNetworkId).Snapshot;
        seen.Kind.Should().Be(EntityKind.Player);
        seen.Look.Should().Be(kin, "observers receive the look in EntityEnteredViewEvent");
        seen.ArchetypeId.Should().Be(0);
    }

    [Fact]
    public async Task ApplyGameData_RaceModifierChanges_RecomputeConnectedPlayersStats()
    {
        RaceCatalog races = RaceCompiler.LoadFromJson(TestRaceJson);
        RecordingOutboundSink sink = new();
        AuthoritativeWorld world = await this.CreateWorldAsync(sink, RaceCatalog.LoadShippedDefaults()).ConfigureAwait(true);
        CharacterRecord kin = Character(Guid.NewGuid(), "Reloaded", new CharacterLook(4242, 0, [0, 0]));
        float before = world.TryEnterWorld(51UL, kin).MaxHealth;

        ApplyRaces(world, races);
        world.StepFixedTick();

        sink.LatestStats[51UL].MaxHealth.Should().Be(before + 30f, "a hot reload of races.json re-reads the race's stat changes");
    }

    [Fact]
    public async Task CreateCharacterAsync_SecondCharacterOnSameAccount_IsRejectedWithCharacterLimitReached()
    {
        RaceCatalog races = RaceCompiler.LoadFromJson(TestRaceJson);
        using TestAccounts auth = this.CreateAuth(races);
        Guid account = await RegisterAsync(auth, "solo_owner").ConfigureAwait(true);

        CharacterLook human = new(1, 0, [0]);
        CharacterCreateOutcome first = await auth.Characters.CreateCharacterAsync(account, "firsthero", human, 0f, 0f).ConfigureAwait(true);
        CharacterCreateOutcome second = await auth.Characters.CreateCharacterAsync(account, "secondhero", human, 0f, 0f).ConfigureAwait(true);

        first.Succeeded.Should().BeTrue();
        second.Succeeded.Should().BeFalse();
        second.FailureReason.Should().Be("character_limit_reached");
    }

    [Fact]
    public async Task TryEnterWorld_WithANewLook_SavesItWithTheCharacterAndIgnoresAnInvalidOne()
    {
        RaceCatalog races = RaceCompiler.LoadFromJson(TestRaceJson);
        using TestAccounts auth = this.CreateAuth(races);
        Guid account = await RegisterAsync(auth, "skin_owner").ConfigureAwait(true);
        CharacterCreateOutcome created = await auth.Characters.CreateCharacterAsync(account, "skinheroo", new CharacterLook(1, 0, [0]), 0f, 0f).ConfigureAwait(true);
        created.Succeeded.Should().BeTrue();
        AuthoritativeWorld world = await this.CreateWorldAsync(new RecordingOutboundSink(), races).ConfigureAwait(true);

        CharacterLook updatedLook = new(4242, 5, [1, 2]);
        world.TryEnterWorld(1UL, created.Character!, updatedLook).Look.Should().Be(updatedLook);
        await world.FlushDirtyPersistenceAsync().ConfigureAwait(true);

        CharacterRecord reloaded = (await _characters.FindByIdAsync(created.Character!.Id).ConfigureAwait(true))!;
        reloaded.Look.Should().Be(updatedLook, "skin changes persist across world re-entry");

        world.TryEnterWorld(1UL, reloaded, new CharacterLook(9999, 0, [0])).Look
            .Should().Be(updatedLook, "invalid looks from races.json are ignored");
    }

    public void Dispose()
    {
        _factory.Dispose();
        SqliteConnection.ClearAllPools();
        if (File.Exists(_dbPath))
        {
            File.Delete(_dbPath);
        }
    }

    private static CharacterRecord Character(Guid account, string name, CharacterLook look) =>
        new(Guid.NewGuid(), account, name, 1, look, 16f * 32f, 16f * 32f, 100f, 100f, 0, [], DateTimeOffset.UnixEpoch);

    private static async Task<Guid> RegisterAsync(TestAccounts auth, string username)
    {
        AuthOutcome registered = await auth.Registration.RegisterAsync(username, "secret-pass", WireProtocol.Version, clientAddress: null).ConfigureAwait(true);
        registered.Status.Should().Be(AuthStatus.Ok);
        return registered.AccountId;
    }

    private static void ApplyRaces(AuthoritativeWorld world, RaceCatalog races)
    {
        string configDir = GameEconomy.FindConfigDirectory(AppContext.BaseDirectory)!;
        NeedsConfig needs = NeedsConfig.LoadFromJson(File.ReadAllText(Path.Combine(configDir, "needs.json")));
        FoodCatalog food = FoodCatalog.LoadFromJson(File.ReadAllText(Path.Combine(configDir, "food.json")), needs.FoodMax);
        world.ApplyGameData(new WorldCatalogSnapshot(GameEconomy.LoadFromDirectory(configDir), needs, food, Races: races));
    }

    private async Task<Guid> AccountAsync(string username)
    {
        using TestAccounts auth = this.CreateAuth(RaceCatalog.LoadShippedDefaults());
        return await RegisterAsync(auth, username).ConfigureAwait(true);
    }

    private TestAccounts CreateAuth(RaceCatalog races) =>
        new(new SqlAccountStore(new SqliteDatabase(_factory)), _characters, new Pbkdf2PasswordHasher(), races: () => races);

    private async Task<AuthoritativeWorld> CreateWorldAsync(RecordingOutboundSink sink, RaceCatalog races)
    {
        AuthoritativeWorld world = TestWorld.Create(sink, d => d with
        {
            ChunkDeltaStore = new SqlChunkDeltaStore(new SqliteDatabase(_factory)),
            CharacterStore = _characters,
            WorldRows = new InMemoryWorldRowsStore(characters: _characters, chunks: new SqlChunkDeltaStore(new SqliteDatabase(_factory))),
            Entropy = TestGameplayEntropy.Create(1337UL),
        });
        await world.InitializeFromStoreAsync().ConfigureAwait(true);
        ApplyRaces(world, races);
        return world;
    }
}

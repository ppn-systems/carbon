// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Carbon.Abstractions.Identity;
using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.World;
using Carbon.Application.World;
using Carbon.Contracts.Common;
using Carbon.Contracts.Common.Characters;
using Carbon.Contracts.Common.Wire;
using Carbon.Contracts.Identity.SignIn;
using Carbon.Host.Security;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Serialization;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>New characters start classless with nothing; characters created with a class keep it (ADR-030).</summary>
public sealed class ClasslessStartTests : IDisposable
{
    private readonly string _dbPath = Path.Combine(Path.GetTempPath(), $"carbon-classless-{Guid.NewGuid():N}.db");
    private readonly CarbonDatabase _factory;
    private readonly CharacterStore _characters;
    private readonly TestAccounts _auth;

    public ClasslessStartTests()
    {
        _factory = CarbonDatabase.CreateInMemory();
        _characters = _factory.Characters;
        _auth = new TestAccounts(_factory.Accounts, _characters, new Pbkdf2PasswordHasher());
    }

    [Fact]
    public async Task CreateCharacterAsync_NewCharacter_IsClasslessWithAnEmptyBagAndNothingEquipped()
    {
        Guid accountId = await this.RegisterAsync("fresh").ConfigureAwait(true);

        CharacterCreateOutcome created = await _auth.Characters.CreateCharacterAsync(accountId, "fresh", TestLooks.Human, 0f, 0f).ConfigureAwait(true);

        created.Succeeded.Should().BeTrue();
        CharacterRecord? stored = await _characters.FindByIdAsync(created.Character!.Id).ConfigureAwait(true);
        stored.Should().NotBeNull();
        stored!.Class.Should().Be(HeroArchetypeClass.None, "no class is chosen at creation");
        InventoryContainer bag = new(PlayerInventoryLayout.TotalCapacity);
        InventoryBinaryCodec.TryDeserializeInto(stored.InventoryBlob, bag).Should().BeTrue("an empty bag is still a readable inventory");
        bag.Slots.ToArray().Should().OnlyContain(s => s.IsEmpty, "bag, hotbar and every equipment slot start empty");
        stored.Gold.Should().Be(0);
    }

    [Fact]
    public async Task TryEnterWorld_NewCharacter_ArrivesEmptyHandedAndClassless()
    {
        Guid accountId = await this.RegisterAsync("arrival").ConfigureAwait(true);
        CharacterCreateOutcome created = await _auth.Characters.CreateCharacterAsync(accountId, "arrival", TestLooks.Human, 0f, 0f).ConfigureAwait(true);
        AuthoritativeWorld world = await this.CreateWorldAsync().ConfigureAwait(true);

        EnterWorldOutcome entered = world.TryEnterWorld(901UL, (await _characters.FindByIdAsync(created.Character!.Id).ConfigureAwait(true))!);

        entered.Status.Should().Be(OpStatus.Ok);
        entered.ClassId.Should().Be((byte)HeroArchetypeClass.None);
        List<(ushort SlotIndex, ItemSlot Slot)> slots = [];
        world.TryGetInventorySnapshot(901UL, slots).Should().BeTrue();
        slots.Should().OnlyContain(s => s.Slot.IsEmpty, "the world must not hand a starter kit to a classless character");
    }

    [Fact]
    public async Task TryEnterWorld_CharacterCreatedWithAClass_KeepsItsClassAndItsKit()
    {
        Guid accountId = await this.RegisterAsync("veteran").ConfigureAwait(true);
        InventoryContainer kit = new(PlayerInventoryLayout.TotalCapacity);
        StarterGameCatalog.GrantStarterLoadout(kit, (byte)HeroArchetypeClass.Ranger);
        CharacterRecord veteran = new(
            Guid.NewGuid(), accountId, "Veteran", 7, default, 0f, 0f, 100f, 100f, 2, InventoryBinaryCodec.Serialize(kit), DateTimeOffset.UnixEpoch,
            Class: HeroArchetypeClass.Ranger);
        (await _characters.TryCreateAsync(veteran).ConfigureAwait(true)).Should().BeTrue();
        AuthoritativeWorld world = await this.CreateWorldAsync().ConfigureAwait(true);

        CharacterRecord? loaded = await _characters.FindByIdAsync(veteran.Id).ConfigureAwait(true);
        EnterWorldOutcome entered = world.TryEnterWorld(902UL, loaded!);

        loaded!.Class.Should().Be(HeroArchetypeClass.Ranger, "existing characters keep their class (no destructive migration)");
        entered.Status.Should().Be(OpStatus.Ok);
        entered.ClassId.Should().Be((byte)HeroArchetypeClass.Ranger);
        List<(ushort SlotIndex, ItemSlot Slot)> slots = [];
        world.TryGetInventorySnapshot(902UL, slots).Should().BeTrue();
        slots.Should().Contain(s => s.Slot.ItemId == StarterGameCatalog.HuntingBow, "the kit it was created with is untouched");
    }

    [Fact]
    public async Task LoginAsync_MismatchedProtocolClient_IsRefused()
    {
        _ = await this.RegisterAsync("oldclient").ConfigureAwait(true);

        AuthOutcome outcome = await _auth.SignIn.LoginAsync("oldclient", "secret-pass", protocolVersion: WireProtocol.Version + 1, clientAddress: null).ConfigureAwait(true);

        outcome.Status.Should().Be(AuthStatus.ProtocolMismatch, "clients on another protocol version must be refused");
    }

    public void Dispose()
    {
        _auth.Dispose();
        _factory.Dispose();
        if (File.Exists(_dbPath))
        {
            File.Delete(_dbPath);
        }
    }

    private async Task<Guid> RegisterAsync(string username)
    {
        AuthOutcome registered = await _auth.Registration.RegisterAsync(username, "secret-pass", WireProtocol.Version, clientAddress: null).ConfigureAwait(true);
        registered.Status.Should().Be(AuthStatus.Ok);
        return registered.AccountId;
    }

    private async Task<AuthoritativeWorld> CreateWorldAsync()
    {
        AuthoritativeWorld world = TestWorld.Create(new RecordingOutboundSink(), d => d with
        {
            ChunkDeltaStore = _factory.ChunkDeltas,
            CharacterStore = _characters,
            WorldRows = TestWorld.EphemeralDatabase.WorldRows,
            Entropy = TestGameplayEntropy.Create(1337UL),
        });
        await world.InitializeFromStoreAsync().ConfigureAwait(true);
        return world;
    }
}

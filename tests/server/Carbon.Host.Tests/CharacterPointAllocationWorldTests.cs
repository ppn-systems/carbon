// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Abstractions.Persistence;
using Carbon.Application.World;
using Carbon.Contracts.Common;
using Carbon.Contracts.Entities;
using Carbon.Contracts.Identity;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Progression.Characters;
using Carbon.Items.Serialization;
using Carbon.Testing;
using FluentAssertions;
using NSubstitute;
using Xunit;
using Carbon.Progression.Skills;
using Carbon.Progression.Serialization;

namespace Carbon.Host.Tests;

/// <summary>Characterization of skill point allocation and skill bar equipping through the world (ADR-048).</summary>
public sealed class CharacterPointAllocationWorldTests
{
    private const ulong ConnectionId = 77UL;

    [Fact]
    public void TryAllocateCharacterPoint_UnknownConnection_IsForbidden()
    {
        Fixture f = new(potential: 1_000UL);

        f.World.TryAllocateCharacterPoint(ConnectionId + 1, PointAllocationKind.Attribute, (ushort)PrimaryAttributeId.MaxHealth, 1)
            .Should().Be(OpStatus.Forbidden, "only a connected player can spend points");
    }

    [Fact]
    public void TryAllocateCharacterPoint_UnknownKind_IsInvalid()
    {
        Fixture f = new(potential: 1_000UL);

        f.World.TryAllocateCharacterPoint(ConnectionId, (PointAllocationKind)9, (ushort)PrimaryAttributeId.MaxHealth, 1).Should().Be(OpStatus.Invalid);
    }

    [Fact]
    public void TryAllocateCharacterPoint_SkillKind_IsForbiddenUnderAdr080()
    {
        Fixture f = new(potential: 1_000UL);

        f.World.TryAllocateCharacterPoint(ConnectionId, PointAllocationKind.Skill, SkillCatalog.AxeMasteryId, 1)
            .Should().Be(OpStatus.Forbidden, "direct skill point allocation is retired in ADR-080");
        f.SavedProgression().GetSkillRank(SkillCatalog.AxeMasteryId).Should().Be(0);
    }

    [Fact]
    public void TryAllocateCharacterPoint_Attribute_RaisesStepSavesAndSyncsImmediately()
    {
        Fixture f = new(potential: 100UL);
        int syncsBefore = f.Sink.StatsSyncs.Count;

        f.World.TryAllocateCharacterPoint(ConnectionId, PointAllocationKind.Attribute, (ushort)PrimaryAttributeId.MaxHealth, 1).Should().Be(OpStatus.Ok);

        f.SavedProgression().GetAttribute(PrimaryAttributeId.MaxHealth).Should().Be(1, "the new step is persisted");
        f.Sink.StatsSyncs.Count.Should().Be(syncsBefore + 1, "outside the tick the stats sync is sent at once");
        CharacterProgressionState synced = new();
        CharacterProgressionBinaryCodec.TryDeserializeInto(f.Sink.LatestStats[ConnectionId].ProgressionBlob.Span, synced).Should().BeTrue();
        synced.GetAttribute(PrimaryAttributeId.MaxHealth).Should().Be(1, "the sync carries the new attribute step");
    }

    [Fact]
    public void TryAllocateCharacterPoint_InsufficientPotential_IsConflict()
    {
        Fixture f = new(potential: 99UL);

        f.World.TryAllocateCharacterPoint(ConnectionId, PointAllocationKind.Attribute, (ushort)PrimaryAttributeId.MaxHealth, 1)
            .Should().Be(OpStatus.Conflict);
        f.SavedProgression().GetAttribute(PrimaryAttributeId.MaxHealth).Should().Be(0);
    }

    [Fact]
    public void TryEquipSkillSlot_SlotOutOfRange_IsInvalid()
    {
        Fixture f = new();

        f.World.TryEquipSkillSlot(ConnectionId, CharacterProgressionState.MaxEquippedSkillSlots, SkillCatalog.ArcaneNovaId).Should().Be(OpStatus.Invalid);
    }

    [Fact]
    public void TryEquipSkillSlot_PassiveOrUnknownSkill_IsInvalid()
    {
        Fixture f = new();

        f.World.TryEquipSkillSlot(ConnectionId, 0, SkillCatalog.AxeMasteryId).Should().Be(OpStatus.Invalid, "passives never sit on the bar");
        f.World.TryEquipSkillSlot(ConnectionId, 0, 9999).Should().Be(OpStatus.Invalid);
    }

    [Fact]
    public void TryEquipSkillSlot_UnlearnedSkill_IsForbidden()
    {
        Fixture f = new();

        f.World.TryEquipSkillSlot(ConnectionId, 0, SkillCatalog.ArcaneNovaId).Should().Be(OpStatus.Forbidden);
    }

    [Fact]
    public void TryEquipSkillSlot_LearnedSkillThenZero_EquipsThenClearsTheSlot()
    {
        CharacterProgressionState prog = new();
        prog.SetSkillRank(SkillCatalog.ArcaneNovaId, 1);
        Fixture f = new(progression: prog);

        f.World.TryEquipSkillSlot(ConnectionId, 3, SkillCatalog.ArcaneNovaId).Should().Be(OpStatus.Ok);
        f.SavedProgression().GetEquippedSkill(3).Should().Be(SkillCatalog.ArcaneNovaId);

        f.World.TryEquipSkillSlot(ConnectionId, 3, 0).Should().Be(OpStatus.Ok);
        f.SavedProgression().GetEquippedSkill(3).Should().Be(0, "skill id 0 clears the slot");
    }

    [Fact]
    public void TryCharacterRespec_WithoutElixir_IsNotFound()
    {
        Fixture f = new(potential: 5_000UL);
        f.World.TryAllocateCharacterPoint(ConnectionId, PointAllocationKind.Attribute, (ushort)PrimaryAttributeId.Attack, 2).Should().Be(OpStatus.Ok);

        f.World.TryCharacterRespec(ConnectionId).Should().Be(OpStatus.NotFound, "respec requires marrow_cleansing_elixir in bag");
        f.SavedProgression().GetAttribute(PrimaryAttributeId.Attack).Should().Be(2);
    }

    [Fact]
    public void TryCharacterRespec_WithoutAllocatedAttributes_IsConflictAndPreservesElixir()
    {
        uint elixirId = ItemRules.LoadShippedDefaults().ItemCatalog.ResolveId("marrow_cleansing_elixir");
        Fixture f = new(potential: 5_000UL, extraItem: (elixirId, 2));

        f.World.TryCharacterRespec(ConnectionId).Should().Be(OpStatus.Conflict, "0 allocated steps must never consume an elixir");
        f.SavedInventoryQuantity(elixirId).Should().Be(2);
    }

    [Fact]
    public void TryCharacterRespec_ConsumesOneElixirRefunds100PercentPotentialAndSyncs()
    {
        uint elixirId = ItemRules.LoadShippedDefaults().ItemCatalog.ResolveId("marrow_cleansing_elixir");
        Fixture f = new(power: 25_000UL, potential: 20_000UL, extraItem: (elixirId, 2));
        f.World.TryAllocateCharacterPoint(ConnectionId, PointAllocationKind.Attribute, (ushort)PrimaryAttributeId.Attack, 4).Should().Be(OpStatus.Ok);
        f.World.TryAllocateCharacterPoint(ConnectionId, PointAllocationKind.Attribute, (ushort)PrimaryAttributeId.MaxHealth, 3).Should().Be(OpStatus.Ok);
        f.Sink.LatestStats[ConnectionId].Potential.Should().BeLessThan(20_000UL);

        f.World.TryCharacterRespec(ConnectionId).Should().Be(OpStatus.Ok);

        f.SavedProgression().GetTotalSpentAttributePoints().Should().Be(0);
        f.Sink.LatestStats[ConnectionId].Potential.Should().Be(20_000UL, "100% of spent Potential is refunded");
        f.Sink.LatestStats[ConnectionId].Power.Should().Be(25_000UL, "Power (SM) is preserved");
        f.SavedInventoryQuantity(elixirId).Should().Be(1, "exactly 1 elixir was consumed");
    }

    private sealed class Fixture
    {
        private readonly Guid _heroId = Guid.NewGuid();

        public Fixture(ulong power = 100UL, ulong potential = 0UL, CharacterProgressionState? progression = null, (uint ItemId, int Qty)? extraItem = null)
        {
            this.Sink = new AuthoritativeWorldMultiplayerTests.RecordingOutboundSink();
            this.World = new AuthoritativeWorld(
                1337UL,
                32f,
                0.0008f,
                30,
                Substitute.For<IChunkDeltaStore>(),
                Substitute.For<ICharacterStore>(),
                this.Sink,
                entropy: TestGameplayEntropy.Create(1337UL), time: new ManualClock());
            InventoryContainer inv = new(PlayerInventoryLayout.TotalCapacity);
            StarterGameCatalog.GrantStarterLoadout(inv);
            if (extraItem is { } bonus)
            {
                inv.SetSlot(8, new ItemSlot(bonus.ItemId, bonus.Qty));
            }
            CharacterRecord hero = new(
                _heroId,
                Guid.NewGuid(),
                "Allocator",
                Power: power,
                Look: default,
                PositionX: this.World.DefaultSpawnWorldPosition.X,
                PositionY: this.World.DefaultSpawnWorldPosition.Y,
                CurrentHealth: 100f,
                MaxHealth: 100f,
                SelectedHotbarSlot: 0,
                InventoryBlob: InventoryBinaryCodec.Serialize(inv),
                UpdatedAtUtc: new DateTimeOffset(2026, 11, 26, 12, 0, 0, TimeSpan.Zero),
                Potential: potential,
                Class: HeroArchetypeClass.Vanguard,
                ProgressionBlob: progression is null ? null : CharacterProgressionBinaryCodec.Serialize(progression));
            this.World.TryEnterWorld(ConnectionId, hero).Status.Should().Be(OpStatus.Ok);
        }

        public AuthoritativeWorld World { get; }

        public AuthoritativeWorldMultiplayerTests.RecordingOutboundSink Sink { get; }

        public CharacterProgressionState SavedProgression()
        {
            this.World.TryGetPendingCharacterSnapshot(_heroId, out CharacterRecord? saved).Should().BeTrue();
            CharacterProgressionState prog = new();
            CharacterProgressionBinaryCodec.TryDeserializeInto(saved!.ProgressionBlob ?? [], prog).Should().BeTrue();
            return prog;
        }

        public int SavedInventoryQuantity(uint itemId)
        {
            this.World.TryGetPendingCharacterSnapshot(_heroId, out CharacterRecord? saved).Should().BeTrue();
            InventoryContainer inv = new(PlayerInventoryLayout.TotalCapacity);
            InventoryBinaryCodec.TryDeserializeInto(saved!.InventoryBlob, inv).Should().BeTrue();
            return inv.CountItem(itemId);
        }
    }
}

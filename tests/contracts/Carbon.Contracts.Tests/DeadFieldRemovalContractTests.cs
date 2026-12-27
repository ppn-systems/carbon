// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Common;
using Carbon.Contracts.Common.Wire;
using Carbon.Contracts.Entities.Attacks;
using Carbon.Contracts.Entities.Attacks.C2S;
using Carbon.Contracts.Entities.Attacks.S2C;
using Carbon.Contracts.Entities.Death;
using Carbon.Contracts.Entities.Death.S2C;
using Carbon.Contracts.Entities.Presence.S2C;
using Carbon.Contracts.Entities.Skills.S2C;
using Carbon.Contracts.Entities.Vitals.S2C;
using Carbon.Contracts.Identity;
using Carbon.Contracts.Identity.Characters.S2C;
using Carbon.Contracts.Identity.SignIn;
using Carbon.Contracts.Identity.SignIn.S2C;
using Carbon.Contracts.Items.Forge;
using Carbon.Contracts.Items.Forge.S2C;
using Carbon.Contracts.Items.Inventory;
using Carbon.Contracts.Items.Inventory.C2S;
using Carbon.Contracts.Items.Inventory.S2C;
using Carbon.Contracts.Items.Traders;
using Carbon.Contracts.Items.Traders.S2C;
using Carbon.Contracts.Maps.Building;
using Carbon.Contracts.Maps.Building.C2S;
using Carbon.Contracts.Maps.Building.S2C;
using Carbon.Contracts.Maps.Harvesting.S2C;
using Xunit;

namespace Carbon.Contracts.Tests;

/// <summary>
/// ADR-038 batch 2 (updated with contiguous <c>[SerializeOrder]</c>): packets whose never-read fields were retired still
/// round-trip every field they keep, and their payload is exactly those fields (fixed-width layout).
/// </summary>
public sealed class DeadFieldRemovalContractTests
{
    [Fact]
    public void EntityLeftViewEvent_RoundTrip_KeepsNetworkIdOnly()
    {
        using EntityLeftViewEvent packet = new() { NetworkId = 0xABCD_0123_4567UL };
        using EntityLeftViewEvent copy = EntityLeftViewEvent.Deserialize(packet.Serialize());

        Assert.Equal(0xABCD_0123_4567UL, copy.NetworkId);
        Assert.Equal(sizeof(ulong), PayloadLength(packet.Serialize()));
    }

    [Fact]
    public void SkillCastEvent_RoundTrip_KeepsCasterSlotAndAim()
    {
        using SkillCastEvent packet = new() { CasterNetworkId = 55UL, AbilitySlot = 2, AimX = 40.5f, AimY = -60.25f };
        using SkillCastEvent copy = SkillCastEvent.Deserialize(packet.Serialize());

        Assert.Equal(55UL, copy.CasterNetworkId);
        Assert.Equal((byte)2, copy.AbilitySlot);
        Assert.Equal(40.5f, copy.AimX);
        Assert.Equal(-60.25f, copy.AimY);
        Assert.Equal(sizeof(ulong) + (2 * sizeof(byte)) + (2 * sizeof(float)), PayloadLength(packet.Serialize()));
    }

    [Fact]
    public void MapPropChangedEvent_RoundTrip_KeepsTileDurabilityDestroyedAndGrowthStage()
    {
        using MapPropChangedEvent packet = new() { TileX = -12, TileY = 300, Durability = 7.5f, IsDestroyed = true, GrowthStage = 1 };
        using MapPropChangedEvent copy = MapPropChangedEvent.Deserialize(packet.Serialize());

        Assert.Equal(-12, copy.TileX);
        Assert.Equal(300, copy.TileY);
        Assert.Equal(7.5f, copy.Durability);
        Assert.True(copy.IsDestroyed);
        Assert.Equal((byte)1, copy.GrowthStage);
        Assert.Equal((2 * sizeof(int)) + sizeof(float) + sizeof(bool) + sizeof(byte), PayloadLength(packet.Serialize()));
    }

    [Fact]
    public void MapStructureChangedEvent_RoundTrip_KeepsTileTypeAndDoor()
    {
        using MapStructureChangedEvent packet = new() { TileX = 9, TileY = -4, StructureType = 3, DoorState = 1 };
        using MapStructureChangedEvent copy = MapStructureChangedEvent.Deserialize(packet.Serialize());

        Assert.Equal(9, copy.TileX);
        Assert.Equal(-4, copy.TileY);
        Assert.Equal((byte)3, copy.StructureType);
        Assert.Equal((byte)1, copy.DoorState);
        Assert.False(copy.IsDamaged);
        Assert.False(copy.NoRoof);
        Assert.Equal((2 * sizeof(int)) + (2 * sizeof(byte)) + (2 * sizeof(bool)), PayloadLength(packet.Serialize()));
    }

    [Fact]
    public void PerformAttack_RoundTrip_KeepsTargetAimAndSlot()
    {
        using PerformAttack packet = new() { TargetNetworkId = 901UL, AimX = 1.5f, AimY = -2.5f, AbilitySlot = 102 };
        using PerformAttack copy = PerformAttack.Deserialize(packet.Serialize());

        Assert.Equal(901UL, copy.TargetNetworkId);
        Assert.Equal(1.5f, copy.AimX);
        Assert.Equal(-2.5f, copy.AimY);
        Assert.Equal((byte)102, copy.AbilitySlot);
        Assert.Equal(sizeof(ulong) + (2 * sizeof(float)) + sizeof(byte), PayloadLength(packet.Serialize()));
    }

    [Fact]
    public void UpgradeInventoryItemReply_RoundTrip_KeepsStatusItemOutcomeLevelAndProtection()
    {
        using UpgradeInventoryItemReply packet = new()
        {
            Status = OpStatus.Ok,
            ItemId = 183,
            Outcome = EnhancementOutcome.Destroyed,
            NewLevel = 0,
            ProtectionConsumed = true,
        };
        using UpgradeInventoryItemReply copy = UpgradeInventoryItemReply.Deserialize(packet.Serialize());

        Assert.Equal(OpStatus.Ok, copy.Status);
        Assert.Equal((ushort)183, copy.ItemId);
        Assert.Equal(EnhancementOutcome.Destroyed, copy.Outcome);
        Assert.Equal((byte)0, copy.NewLevel);
        Assert.True(copy.ProtectionConsumed);
        // What ADR-197 added: three bytes of counts, the gold, the reason and two empty arrays behind their lengths.
        int series = (3 * sizeof(byte)) + sizeof(long) + sizeof(byte) + (2 * sizeof(int));
        Assert.Equal(sizeof(byte) + sizeof(ushort) + sizeof(byte) + sizeof(byte) + sizeof(bool) + series, PayloadLength(packet.Serialize()));
    }

    [Fact]
    public void EnhancementAnnouncedEvent_RoundTrip_KeepsNameItemOutcomeAndLevel()
    {
        using EnhancementAnnouncedEvent packet = new() { PlayerName = "Smith", ItemId = 31, Outcome = EnhancementOutcome.Success, Level = 8 };
        using EnhancementAnnouncedEvent copy = EnhancementAnnouncedEvent.Deserialize(packet.Serialize());

        Assert.Equal("Smith", copy.PlayerName);
        Assert.Equal((ushort)31, copy.ItemId);
        Assert.Equal(EnhancementOutcome.Success, copy.Outcome);
        Assert.Equal((byte)8, copy.Level);
    }

    [Fact]
    public void PlayerOxygenChangedEvent_RoundTrip_KeepsOxygenOnly()
    {
        using PlayerOxygenChangedEvent packet = new() { OxygenMs = 12_500U, MaxOxygenMs = 30_000U };
        using PlayerOxygenChangedEvent copy = PlayerOxygenChangedEvent.Deserialize(packet.Serialize());

        Assert.Equal(12_500U, copy.OxygenMs);
        Assert.Equal(30_000U, copy.MaxOxygenMs);
        Assert.Equal(2 * sizeof(uint), PayloadLength(packet.Serialize()));
    }

    [Fact]
    public void ItemDurabilityAlertEvent_RoundTrip_KeepsKindItemAndLevel()
    {
        using ItemDurabilityAlertEvent packet = new() { Kind = DurabilityAlertKind.AboutToBreak, ItemId = 18, UpgradeLevel = 7 };
        using ItemDurabilityAlertEvent copy = ItemDurabilityAlertEvent.Deserialize(packet.Serialize());

        Assert.Equal(DurabilityAlertKind.AboutToBreak, copy.Kind);
        Assert.Equal((ushort)18, copy.ItemId);
        Assert.Equal((byte)7, copy.UpgradeLevel);
        Assert.Equal(sizeof(byte) + sizeof(ushort) + sizeof(byte), PayloadLength(packet.Serialize()));
    }

    [Fact]
    public void OpenTraderReply_RoundTrip_KeepsStockPricesAndRepairFlag()
    {
        ushort[] itemIds = [4, 9];
        int[] unitPrices = [2, 15];
        ushort[] stocked = [20, 5];
        ushort[] remaining = [18, 5];
        ushort[] sellItemIds = [4];
        int[] sellPrices = [1];

        using OpenTraderReply packet = new()
        {
            TraderNetworkId = 77UL,
            Kind = TraderKind.Merchant,
            Epoch = 12L,
            SecondsUntilRestock = 600,
            ItemIds = itemIds,
            UnitPrices = unitPrices,
            Stocked = stocked,
            Remaining = remaining,
            SellItemIds = sellItemIds,
            SellPrices = sellPrices,
            CanRepair = true,
        };
        using OpenTraderReply copy = OpenTraderReply.Deserialize(packet.Serialize());

        Assert.Equal(77UL, copy.TraderNetworkId);
        Assert.Equal(TraderKind.Merchant, copy.Kind);
        Assert.Equal(12L, copy.Epoch);
        Assert.Equal(600, copy.SecondsUntilRestock);
        Assert.Equal(packet.ItemIds.ToArray(), copy.ItemIds.ToArray());
        Assert.Equal(packet.UnitPrices.ToArray(), copy.UnitPrices.ToArray());
        Assert.Equal(packet.Stocked.ToArray(), copy.Stocked.ToArray());
        Assert.Equal(packet.Remaining.ToArray(), copy.Remaining.ToArray());
        Assert.Equal(packet.SellItemIds.ToArray(), copy.SellItemIds.ToArray());
        Assert.Equal(packet.SellPrices.ToArray(), copy.SellPrices.ToArray());
        Assert.True(copy.CanRepair);
    }

    [Fact]
    public void EntityAttackPhaseEvent_RoundTrip_KeepsShapeTimingAndProgress()
    {
        using EntityAttackPhaseEvent packet = new()
        {
            NetworkId = 77UL,
            AttackKind = AttackKind.Spell,
            Phase = AttackPhase.Windup,
            Shape = AttackAreaShape.Cone,
            TargetX = 12.5f,
            TargetY = -4f,
            DirectionX = 0.6f,
            DirectionY = 0.8f,
            AreaRadius = 42f,
            HalfAngleRadians = 0.5f,
            PhaseDurationTicks = 24,
            Progress = 0.25f,
        };
        using EntityAttackPhaseEvent copy = EntityAttackPhaseEvent.Deserialize(packet.Serialize());

        Assert.Equal(77UL, copy.NetworkId);
        Assert.Equal(AttackKind.Spell, copy.AttackKind);
        Assert.Equal(AttackPhase.Windup, copy.Phase);
        Assert.Equal(AttackAreaShape.Cone, copy.Shape);
        Assert.Equal(12.5f, copy.TargetX);
        Assert.Equal(-4f, copy.TargetY);
        Assert.Equal(0.6f, copy.DirectionX);
        Assert.Equal(0.8f, copy.DirectionY);
        Assert.Equal(42f, copy.AreaRadius);
        Assert.Equal(0.5f, copy.HalfAngleRadians);
        Assert.Equal((ushort)24, copy.PhaseDurationTicks);
        Assert.Equal(0.25f, copy.Progress);
        Assert.Equal(sizeof(ulong) + (4 * sizeof(byte)) + (6 * sizeof(float)) + sizeof(ushort) + sizeof(float), PayloadLength(packet.Serialize()));
    }

    [Fact]
    public void PlayerDiedEvent_RoundTrip_KeepsCauseKillerAndDroppedGold()
    {
        using PlayerDiedEvent packet = new() { Cause = DeathCause.Monster, KillerArchetypeId = 40, GoldDropped = 1250L, LootLifetimeSeconds = 300, ReviveDiamonds = 3 };
        using PlayerDiedEvent copy = PlayerDiedEvent.Deserialize(packet.Serialize());

        Assert.Equal(DeathCause.Monster, copy.Cause);
        Assert.Equal((ushort)40, copy.KillerArchetypeId);
        Assert.Equal(1250L, copy.GoldDropped);
        Assert.Equal((ushort)300, copy.LootLifetimeSeconds);
        Assert.Equal(3, copy.ReviveDiamonds);
        Assert.Equal(sizeof(byte) + sizeof(ushort) + sizeof(long) + sizeof(ushort) + sizeof(int), PayloadLength(packet.Serialize()));
    }

    [Fact]
    public void MutationResult_RoundTrip_KeepsStatusAndTheRequestItAnswers()
    {
        using MutationResult packet = new() { Status = OpStatus.Conflict, RequestOpCode = IdentityOpCode.CreateCharacter };
        using MutationResult copy = MutationResult.Deserialize(packet.Serialize());

        Assert.Equal(OpStatus.Conflict, copy.Status);
        Assert.Equal(IdentityOpCode.CreateCharacter, copy.RequestOpCode);
        Assert.Equal(sizeof(byte) + sizeof(ushort), PayloadLength(packet.Serialize()));
    }

    [Fact]
    public void SignInReply_RoundTrip_KeepsStatusAndAccount()
    {
        Guid account = Guid.NewGuid();
        using SignInReply packet = new() { Status = AuthStatus.Ok, AccountId = account };
        using SignInReply copy = SignInReply.Deserialize(packet.Serialize());

        Assert.Equal(AuthStatus.Ok, copy.Status);
        Assert.Equal(account, copy.AccountId);
        Assert.Equal(sizeof(byte) + 16, PayloadLength(packet.Serialize()));
    }

    [Fact]
    public void SelectCharacterReply_RoundTrip_KeepsTheWorldParameters()
    {
        using SelectCharacterReply packet = new() { Status = OpStatus.Ok, PlayerNetworkId = 55UL, WorldSeed = 1337UL, TileSize = 32f, Frequency = 0.0008f, TickRate = 30 };
        using SelectCharacterReply copy = SelectCharacterReply.Deserialize(packet.Serialize());

        Assert.Equal(55UL, copy.PlayerNetworkId);
        Assert.Equal(1337UL, copy.WorldSeed);
        Assert.Equal(32f, copy.TileSize);
        Assert.Equal(0.0008f, copy.Frequency);
        Assert.Equal((ushort)30, copy.TickRate);
    }

    [Fact]
    public void PlaceStructure_RoundTrip_KeepsTileAndType()
    {
        using PlaceStructure packet = new() { TileX = -100, TileY = 250, StructureType = StructureKind.WoodDoor, Rotation = StructureRotation.South };
        using PlaceStructure copy = PlaceStructure.Deserialize(packet.Serialize());

        Assert.Equal(-100, copy.TileX);
        Assert.Equal(250, copy.TileY);
        Assert.Equal(StructureKind.WoodDoor, copy.StructureType);
        Assert.Equal(StructureRotation.South, copy.Rotation);
        Assert.Equal((2 * sizeof(int)) + (2 * sizeof(byte)), PayloadLength(packet.Serialize()));
    }

    [Fact]
    public void Version_IsAtLeastOneSinceTheDeadFieldsLeftTheLayout() =>
        Assert.True(WireProtocol.Version >= 1, $"protocol {WireProtocol.Version} still uses the layouts with the dead fields");

    /// <summary>Bytes after the frame header, measured against a packet with no fields at all.</summary>
    private static int PayloadLength(byte[] frame)
    {
        using ListInventory empty = new();
        return frame.Length - empty.Serialize().Length;
    }
}

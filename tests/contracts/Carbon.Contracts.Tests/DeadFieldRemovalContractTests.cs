// Copyright (c) 2026 PPN Systems. All rights reserved.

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
using Carbon.Contracts.Maps.Building.C2S;
using Carbon.Contracts.Maps.Building.S2C;
using Carbon.Contracts.Maps.Harvesting.S2C;
using System;
using Xunit;

namespace Carbon.Contracts.Tests;

/// <summary>
/// ADR-038 batch 2 (updated with contiguous <c>[SerializeOrder]</c>): packets whose never-read fields were retired still
/// round-trip every field they keep, and their payload is exactly those fields (fixed-width layout).
/// </summary>
public sealed class DeadFieldRemovalContractTests
{
    [Fact]
    public void EntityDespawn_RoundTrip_KeepsNetworkIdOnly()
    {
        using EntityDespawn packet = new() { NetworkId = 0xABCD_0123_4567UL };
        using EntityDespawn copy = EntityDespawn.Deserialize(packet.Serialize());

        Assert.Equal(0xABCD_0123_4567UL, copy.NetworkId);
        Assert.Equal(sizeof(ulong), PayloadLength(packet.Serialize()));
    }

    [Fact]
    public void SkillCastBroadcast_RoundTrip_KeepsCasterSlotAndAim()
    {
        using SkillCastBroadcast packet = new() { CasterNetworkId = 55UL, AbilitySlot = 2, AimX = 40.5f, AimY = -60.25f };
        using SkillCastBroadcast copy = SkillCastBroadcast.Deserialize(packet.Serialize());

        Assert.Equal(55UL, copy.CasterNetworkId);
        Assert.Equal((byte)2, copy.AbilitySlot);
        Assert.Equal(40.5f, copy.AimX);
        Assert.Equal(-60.25f, copy.AimY);
        Assert.Equal(sizeof(ulong) + (2 * sizeof(byte)) + (2 * sizeof(float)), PayloadLength(packet.Serialize()));
    }

    [Fact]
    public void MapPropChanged_RoundTrip_KeepsTileDurabilityDestroyedAndGrowthStage()
    {
        using MapPropChanged packet = new() { TileX = -12, TileY = 300, Durability = 7.5f, IsDestroyed = true, GrowthStage = 1 };
        using MapPropChanged copy = MapPropChanged.Deserialize(packet.Serialize());

        Assert.Equal(-12, copy.TileX);
        Assert.Equal(300, copy.TileY);
        Assert.Equal(7.5f, copy.Durability);
        Assert.True(copy.IsDestroyed);
        Assert.Equal((byte)1, copy.GrowthStage);
        Assert.Equal((2 * sizeof(int)) + sizeof(float) + sizeof(bool) + sizeof(byte), PayloadLength(packet.Serialize()));
    }

    [Fact]
    public void MapStructureChanged_RoundTrip_KeepsTileTypeAndDoor()
    {
        using MapStructureChanged packet = new() { TileX = 9, TileY = -4, StructureType = 3, DoorState = 1 };
        using MapStructureChanged copy = MapStructureChanged.Deserialize(packet.Serialize());

        Assert.Equal(9, copy.TileX);
        Assert.Equal(-4, copy.TileY);
        Assert.Equal((byte)3, copy.StructureType);
        Assert.Equal((byte)1, copy.DoorState);
        Assert.False(copy.IsDamaged);
        Assert.False(copy.NoRoof);
        Assert.Equal((2 * sizeof(int)) + (2 * sizeof(byte)) + (2 * sizeof(bool)), PayloadLength(packet.Serialize()));
    }

    [Fact]
    public void EntityAttackInput_RoundTrip_KeepsTargetAimAndSlot()
    {
        using EntityAttackInput packet = new() { TargetNetworkId = 901UL, AimX = 1.5f, AimY = -2.5f, AbilitySlot = 102 };
        using EntityAttackInput copy = EntityAttackInput.Deserialize(packet.Serialize());

        Assert.Equal(901UL, copy.TargetNetworkId);
        Assert.Equal(1.5f, copy.AimX);
        Assert.Equal(-2.5f, copy.AimY);
        Assert.Equal((byte)102, copy.AbilitySlot);
        Assert.Equal(sizeof(ulong) + (2 * sizeof(float)) + sizeof(byte), PayloadLength(packet.Serialize()));
    }

    [Fact]
    public void EnhancementResult_RoundTrip_KeepsStatusItemOutcomeLevelAndProtection()
    {
        using EnhancementResult packet = new()
        {
            Status = OpStatus.Ok,
            ItemId = 183,
            Outcome = EnhancementOutcome.Destroyed,
            NewLevel = 0,
            ProtectionConsumed = true,
        };
        using EnhancementResult copy = EnhancementResult.Deserialize(packet.Serialize());

        Assert.Equal(OpStatus.Ok, copy.Status);
        Assert.Equal((ushort)183, copy.ItemId);
        Assert.Equal(EnhancementOutcome.Destroyed, copy.Outcome);
        Assert.Equal((byte)0, copy.NewLevel);
        Assert.True(copy.ProtectionConsumed);
        Assert.Equal(sizeof(byte) + sizeof(ushort) + sizeof(byte) + sizeof(byte) + sizeof(bool), PayloadLength(packet.Serialize()));
    }

    [Fact]
    public void EnhancementAnnouncement_RoundTrip_KeepsNameItemOutcomeAndLevel()
    {
        using EnhancementAnnouncement packet = new() { PlayerName = "Smith", ItemId = 31, Outcome = EnhancementOutcome.Success, Level = 8 };
        using EnhancementAnnouncement copy = EnhancementAnnouncement.Deserialize(packet.Serialize());

        Assert.Equal("Smith", copy.PlayerName);
        Assert.Equal((ushort)31, copy.ItemId);
        Assert.Equal(EnhancementOutcome.Success, copy.Outcome);
        Assert.Equal((byte)8, copy.Level);
    }

    [Fact]
    public void PlayerOxygenSync_RoundTrip_KeepsOxygenOnly()
    {
        using PlayerOxygenSync packet = new() { OxygenMs = 12_500U, MaxOxygenMs = 30_000U };
        using PlayerOxygenSync copy = PlayerOxygenSync.Deserialize(packet.Serialize());

        Assert.Equal(12_500U, copy.OxygenMs);
        Assert.Equal(30_000U, copy.MaxOxygenMs);
        Assert.Equal(2 * sizeof(uint), PayloadLength(packet.Serialize()));
    }

    [Fact]
    public void ItemDurabilityAlert_RoundTrip_KeepsKindItemAndLevel()
    {
        using ItemDurabilityAlert packet = new() { Kind = DurabilityAlertKind.AboutToBreak, ItemId = 18, UpgradeLevel = 7 };
        using ItemDurabilityAlert copy = ItemDurabilityAlert.Deserialize(packet.Serialize());

        Assert.Equal(DurabilityAlertKind.AboutToBreak, copy.Kind);
        Assert.Equal((ushort)18, copy.ItemId);
        Assert.Equal((byte)7, copy.UpgradeLevel);
        Assert.Equal(sizeof(byte) + sizeof(ushort) + sizeof(byte), PayloadLength(packet.Serialize()));
    }

    [Fact]
    public void TraderStock_RoundTrip_KeepsStockPricesAndRepairFlag()
    {
        ushort[] itemIds = [4, 9];
        int[] unitPrices = [2, 15];
        ushort[] stocked = [20, 5];
        ushort[] remaining = [18, 5];
        ushort[] sellItemIds = [4];
        int[] sellPrices = [1];

        using TraderStock packet = new()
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
        using TraderStock copy = TraderStock.Deserialize(packet.Serialize());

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
    public void EntityAttackPhase_RoundTrip_KeepsShapeTimingAndProgress()
    {
        using EntityAttackPhase packet = new()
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
        using EntityAttackPhase copy = EntityAttackPhase.Deserialize(packet.Serialize());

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
    public void PlayerDeath_RoundTrip_KeepsCauseKillerAndDroppedGold()
    {
        using PlayerDeath packet = new() { Cause = DeathCause.Monster, KillerArchetypeId = 40, GoldDropped = 1250L, LootLifetimeSeconds = 300, ReviveDiamonds = 3 };
        using PlayerDeath copy = PlayerDeath.Deserialize(packet.Serialize());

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
        using MutationResult packet = new() { Status = OpStatus.Conflict, RequestOpCode = IdentityOpCode.CharacterCreate };
        using MutationResult copy = MutationResult.Deserialize(packet.Serialize());

        Assert.Equal(OpStatus.Conflict, copy.Status);
        Assert.Equal(IdentityOpCode.CharacterCreate, copy.RequestOpCode);
        Assert.Equal(sizeof(byte) + sizeof(ushort), PayloadLength(packet.Serialize()));
    }

    [Fact]
    public void AuthResult_RoundTrip_KeepsStatusAndAccount()
    {
        Guid account = Guid.NewGuid();
        using AuthResult packet = new() { Status = AuthStatus.Ok, AccountId = account };
        using AuthResult copy = AuthResult.Deserialize(packet.Serialize());

        Assert.Equal(AuthStatus.Ok, copy.Status);
        Assert.Equal(account, copy.AccountId);
        Assert.Equal(sizeof(byte) + 16, PayloadLength(packet.Serialize()));
    }

    [Fact]
    public void CharacterEnterWorld_RoundTrip_KeepsTheWorldParameters()
    {
        using CharacterEnterWorld packet = new() { Status = OpStatus.Ok, PlayerNetworkId = 55UL, WorldSeed = 1337UL, TileSize = 32f, Frequency = 0.0008f, TickRate = 30 };
        using CharacterEnterWorld copy = CharacterEnterWorld.Deserialize(packet.Serialize());

        Assert.Equal(55UL, copy.PlayerNetworkId);
        Assert.Equal(1337UL, copy.WorldSeed);
        Assert.Equal(32f, copy.TileSize);
        Assert.Equal(0.0008f, copy.Frequency);
        Assert.Equal((ushort)30, copy.TickRate);
    }

    [Fact]
    public void MapStructurePlace_RoundTrip_KeepsTileAndType()
    {
        using MapStructurePlace packet = new() { TileX = -100, TileY = 250, StructureType = 3, Rotation = 2 };
        using MapStructurePlace copy = MapStructurePlace.Deserialize(packet.Serialize());

        Assert.Equal(-100, copy.TileX);
        Assert.Equal(250, copy.TileY);
        Assert.Equal((byte)3, copy.StructureType);
        Assert.Equal((byte)2, copy.Rotation);
        Assert.Equal((2 * sizeof(int)) + (2 * sizeof(byte)), PayloadLength(packet.Serialize()));
    }

    [Fact]
    public void Version_IsAtLeastOneSinceTheDeadFieldsLeftTheLayout() =>
        Assert.True(WireProtocol.Version >= 1, $"protocol {WireProtocol.Version} still uses the layouts with the dead fields");

    /// <summary>Bytes after the frame header, measured against a packet with no fields at all.</summary>
    private static int PayloadLength(byte[] frame)
    {
        using InventoryRequest empty = new();
        return frame.Length - empty.Serialize().Length;
    }
}

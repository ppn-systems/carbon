// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Carbon.Contracts.Common;
using Carbon.Contracts.Common.Characters;
using Carbon.Contracts.Common.Wire;
using Carbon.Contracts.Entities;
using Carbon.Contracts.Entities.Attacks;
using Carbon.Contracts.Entities.Attacks.S2C;
using Carbon.Contracts.Entities.Death;
using Carbon.Contracts.Entities.Death.C2S;
using Carbon.Contracts.Entities.Death.S2C;
using Carbon.Contracts.Entities.Growth;
using Carbon.Contracts.Entities.Growth.C2S;
using Carbon.Contracts.Entities.Presence.C2S;
using Carbon.Contracts.Entities.Presence.S2C;
using Carbon.Contracts.Entities.Skills;
using Carbon.Contracts.Entities.Skills.S2C;
using Carbon.Contracts.Entities.Vitals;
using Carbon.Contracts.Entities.Vitals.C2S;
using Carbon.Contracts.Entities.Vitals.S2C;
using Carbon.Contracts.Identity.Characters;
using Carbon.Contracts.Identity.Characters.C2S;
using Carbon.Contracts.Identity.Characters.S2C;
using Carbon.Contracts.Identity.SignIn.C2S;
using Carbon.Contracts.Items.Forge.C2S;
using Carbon.Contracts.Items.Inventory;
using Carbon.Contracts.Items.Inventory.C2S;
using Carbon.Contracts.Items.Inventory.S2C;
using Nalix.Abstractions.Serialization;
using Xunit;

namespace Carbon.Contracts.Tests;

public sealed class ProtocolContractGuardTests
{
    [Fact]
    public void AllPackets_SerializeOrders_AreContiguousFromZero()
    {
        foreach (Type packetType in ContractAssemblies.Packets)
        {
            List<int> orders = [];
            foreach (PropertyInfo prop in packetType.GetProperties(BindingFlags.Public | BindingFlags.Instance))
            {
                SerializeOrderAttribute? attr = prop.GetCustomAttribute<SerializeOrderAttribute>();
                if (attr is not null)
                {
                    orders.Add(attr.Order);
                }
            }

            int[] sorted = [.. orders.OrderBy(static o => o)];
            int[] expected = [.. Enumerable.Range(0, sorted.Length)];
            Assert.True(
                sorted.SequenceEqual(expected),
                $"Packet {packetType.Name} must have unique contiguous [SerializeOrder] values 0..{Math.Max(0, sorted.Length - 1)}, found [{string.Join(", ", sorted)}].");
        }
    }

    [Fact]
    public void NewContracts_RoundTrip_PreservesPayloads()
    {
        using SignIn login = new() { Username = "hero_01", Password = "secret_password" };
        using SignIn loginCopy = SignIn.Deserialize(login.Serialize());
        Assert.Equal("hero_01", loginCopy.Username);
        Assert.Equal("secret_password", loginCopy.Password);
        Assert.Equal(WireProtocol.Version, loginCopy.ClientProtocolVersion);

        Guid cid = Guid.NewGuid();
        using ListCharactersReply summary = new()
        {
            CharacterId = cid,
            Name = "Aria",
            Power = 75_000UL,
            ZoneTier = 2,
            PositionX = 123.5f,
            PositionY = -45.25f,
            RaceId = 1,
            BodyType = 1,
            AppearanceOptions = [3, 2, 1, 0],
            ClassId = (byte)HeroArchetypeClass.Arcanist,
            Traits = CharacterTraits.StarterLoadoutGranted | CharacterTraits.ForgeUnlocked,
        };
        using ListCharactersReply summaryCopy = ListCharactersReply.Deserialize(summary.Serialize());
        Assert.Equal(cid, summaryCopy.CharacterId);
        Assert.Equal("Aria", summaryCopy.Name);
        Assert.Equal(75_000UL, summaryCopy.Power);
        Assert.Equal((byte)2, summaryCopy.ZoneTier);
        Assert.Equal((ushort)1, summaryCopy.RaceId);
        Assert.Equal((byte)1, summaryCopy.BodyType);
        Assert.Equal([3, 2, 1, 0], summaryCopy.AppearanceOptions);
        Assert.Equal((byte)HeroArchetypeClass.Arcanist, summaryCopy.ClassId);
        Assert.Equal(CharacterTraits.StarterLoadoutGranted | CharacterTraits.ForgeUnlocked, summaryCopy.Traits);

        byte[] enterProgBlob = [1, 5, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0];
        using SelectCharacterReply enter = new()
        {
            Status = Carbon.Contracts.Common.OpStatus.Ok,
            PlayerNetworkId = 55UL,
            WorldSeed = 1337UL,
            TileSize = 32f,
            Frequency = 0.0008f,
            PositionX = 10f,
            PositionY = 20f,
            ServerTick = 120UL,
            TickRate = 30,
            RaceId = 7,
            BodyType = 2,
            AppearanceOptions = [1, 1, 0],
            ClassId = (byte)HeroArchetypeClass.Ranger,
            Traits = CharacterTraits.StarterLoadoutGranted,
            UnlockedSkillMask = 0b0101UL,
            ProgressionBlob = enterProgBlob,
        };
        using SelectCharacterReply enterCopy = SelectCharacterReply.Deserialize(enter.Serialize());
        Assert.Equal((ushort)7, enterCopy.RaceId);
        Assert.Equal((byte)2, enterCopy.BodyType);
        Assert.Equal([1, 1, 0], enterCopy.AppearanceOptions);
        Assert.Equal(55UL, enterCopy.PlayerNetworkId);
        Assert.Equal((byte)HeroArchetypeClass.Ranger, enterCopy.ClassId);
        Assert.Equal(CharacterTraits.StarterLoadoutGranted, enterCopy.Traits);
        Assert.Equal(0b0101UL, enterCopy.UnlockedSkillMask);
        Assert.Equal(enter.ProgressionBlob.ToArray(), enterCopy.ProgressionBlob.ToArray());

        using EntityDeltaBatchEvent batch = new()
        {
            ServerTick = 900,
            LastProcessedClientTick = 42,
            SelfPositionX = 10f,
            SelfPositionY = 20f,
            NetworkIds = new ulong[] { 1001UL, 1002UL },
            PositionsX = new float[] { 11f, 22f },
            PositionsY = new float[] { 33f, 44f },
            VelocitiesX = new float[] { 1f, -1f },
            VelocitiesY = new float[] { 0f, 2f },
            CurrentHealths = new float[] { 100f, 80f },
        };
        using EntityDeltaBatchEvent batchCopy = EntityDeltaBatchEvent.Deserialize(batch.Serialize());
        Assert.Equal(900UL, batchCopy.ServerTick);
        Assert.Equal(batch.NetworkIds.ToArray(), batchCopy.NetworkIds.ToArray());
        Assert.Equal(batch.CurrentHealths.ToArray(), batchCopy.CurrentHealths.ToArray());

        using ListInventoryReply slot = new()
        {
            SlotIndex = 3,
            ItemId = 404,
            Count = 12,
            Durability = 87.5f,
            UpgradeLevel = 5,
            FreshnessSeconds = 612.25f,
        };
        using ListInventoryReply slotCopy = ListInventoryReply.Deserialize(slot.Serialize());
        Assert.Equal(612.25f, slotCopy.FreshnessSeconds);

        using InventorySlotChangedEvent changed = new() { SlotIndex = 4, ItemId = 121, Count = 3, FreshnessSeconds = 90.5f };
        using InventorySlotChangedEvent changedCopy = InventorySlotChangedEvent.Deserialize(changed.Serialize());
        Assert.Equal((ushort)121, changedCopy.ItemId);
        Assert.Equal(90.5f, changedCopy.FreshnessSeconds);
        Assert.Equal((ushort)3, slotCopy.SlotIndex);
        Assert.Equal((ushort)404, slotCopy.ItemId);
        Assert.Equal(12, slotCopy.Count);
        Assert.Equal(87.5f, slotCopy.Durability);
        Assert.Equal((byte)5, slotCopy.UpgradeLevel);

        using PlayerStatsChangedEvent stats = new()
        {
            Power = 4_500UL,
            Potential = 210UL,
            CurrentHealth = 125f,
            MaxHealth = 150f,
            CurrentMana = 92f,
            MaxMana = 120f,
            CurrentStamina = 85f,
            MaxStamina = 115f,
            Defense = 18f,
            Traits = CharacterTraits.StarterLoadoutGranted,
            UnlockedSkillMask = CharacterSkillMask.Whirlwind | CharacterSkillMask.VitalSurge,
            CooldownSkillIds = new ushort[] { 1, 3 },
            CooldownRemainingSeconds = new float[] { 1.5f, 4.2f },
            Food = 42.5f,
            MaxFood = 100f,
            HungerState = 1,
            Malnutrition = 0.25f,
            Mood = 38f,
            FoodPoisoned = true,
            EatProgress = 0.5f,
            Rest = 61.5f,
            MaxRest = 100f,
            RestState = 1,
            RestMode = RestMode.SleepingComfortable,
            TrainingSkillId = 2,
            TrainingTargetRank = 4,
            TrainingFinishUtcMs = 1_765_000_000_000L,
        };
        using PlayerStatsChangedEvent statsCopy = PlayerStatsChangedEvent.Deserialize(stats.Serialize());
        Assert.Equal(42.5f, statsCopy.Food);
        Assert.Equal(100f, statsCopy.MaxFood);
        Assert.Equal((byte)1, statsCopy.HungerState);
        Assert.Equal(0.25f, statsCopy.Malnutrition);
        Assert.Equal(38f, statsCopy.Mood);
        Assert.True(statsCopy.FoodPoisoned);
        Assert.Equal(0.5f, statsCopy.EatProgress);
        Assert.Equal(61.5f, statsCopy.Rest);
        Assert.Equal(100f, statsCopy.MaxRest);
        Assert.Equal((byte)1, statsCopy.RestState);
        Assert.Equal(RestMode.SleepingComfortable, statsCopy.RestMode);

        using SetResting restRequest = new() { Rest = true };
        using SetResting restCopy = SetResting.Deserialize(restRequest.Serialize());
        Assert.True(restCopy.Rest);
        Assert.Equal(EntityOpCode.SetResting, SetResting.StaticOpCode);
        Assert.Equal(4_500UL, statsCopy.Power);
        Assert.Equal(210UL, statsCopy.Potential);
        Assert.Equal(18f, statsCopy.Defense);
        Assert.Equal((ushort)2, statsCopy.TrainingSkillId);
        Assert.Equal((byte)4, statsCopy.TrainingTargetRank);
        Assert.Equal(1_765_000_000_000L, statsCopy.TrainingFinishUtcMs);
        Assert.Equal(CharacterTraits.StarterLoadoutGranted, statsCopy.Traits);
        Assert.Equal(CharacterSkillMask.Whirlwind | CharacterSkillMask.VitalSurge, statsCopy.UnlockedSkillMask);
        Assert.Equal([1, 3], statsCopy.CooldownSkillIds.ToArray());
        Assert.Equal([1.5f, 4.2f], statsCopy.CooldownRemainingSeconds.ToArray());

        using EntityEquipmentChangedEvent eq = new()
        {
            NetworkId = 77UL,
            EquippedHeadId = 17,
            EquippedChestId = 18,
            EquippedLegsId = 19,
            EquippedFeetId = 20,
            EquippedWeaponId = 3,
            WeaponUpgradeLevel = 6,
            Power = 5_200UL,
            MaxHealth = 215f,
        };
        using EntityEquipmentChangedEvent eqCopy = EntityEquipmentChangedEvent.Deserialize(eq.Serialize());
        Assert.Equal(77UL, eqCopy.NetworkId);
        Assert.Equal((ushort)18, eqCopy.EquippedChestId);
        Assert.Equal((byte)6, eqCopy.WeaponUpgradeLevel);
        Assert.Equal(5_200UL, eqCopy.Power);
        Assert.Equal(215f, eqCopy.MaxHealth);

        using SelectCharacterReply enterFull = new()
        {
            Status = OpStatus.Ok,
            PlayerNetworkId = 11UL,
            WorldSeed = 1337UL,
            SelectedHotbarSlot = 2,
            Power = 7_500UL,
            Potential = 340UL,
            CurrentHealth = 185f,
            MaxHealth = 210f,
            CurrentMana = 95f,
            MaxMana = 140f,
            CurrentStamina = 112f,
            MaxStamina = 136f,
            Defense = 24f,
        };
        using SelectCharacterReply enterFullCopy = SelectCharacterReply.Deserialize(enterFull.Serialize());
        Assert.Equal((byte)2, enterFullCopy.SelectedHotbarSlot);
        Assert.Equal(7_500UL, enterFullCopy.Power);
        Assert.Equal(340UL, enterFullCopy.Potential);
        Assert.Equal(24f, enterFullCopy.Defense);

        Assert.Equal((byte)102, AbilityInputEncoding.EncodeSkill(2));
        Assert.True(AbilityInputEncoding.TryDecodeSkill(102, out ushort decodedSkill));
        Assert.Equal((ushort)2, decodedSkill);
        Assert.False(AbilityInputEncoding.TryDecodeSkill(2, out _));
        Assert.True(AbilityInputEncoding.TryDecodePlayerProjectileCast(AbilityInputEncoding.EncodePlayerProjectileCast(6), out byte pProj));
        Assert.Equal((byte)6, pProj);
        Assert.Equal((byte)8, (byte)OpStatus.EnhancementFailed);

        using MoveInventorySlot move = new() { FromSlot = 9, ToSlot = 37, SequenceId = 12 };
        using MoveInventorySlot moveCopy = MoveInventorySlot.Deserialize(move.Serialize());
        Assert.Equal((ushort)37, moveCopy.ToSlot);

        using UpgradeInventoryItem upg = new() { SlotIndex = 2, SequenceId = 3 };
        using UpgradeInventoryItem upgCopy = UpgradeInventoryItem.Deserialize(upg.Serialize());
        Assert.Equal((ushort)2, upgCopy.SlotIndex);

        using CreateCharacter charCreate = new()
        {
            CharacterName = "Spellweaver",
            RaceId = 1,
            AppearanceOptions = [2, 0],
        };
        using CreateCharacter charCreateCopy = CreateCharacter.Deserialize(charCreate.Serialize());
        Assert.Equal("Spellweaver", charCreateCopy.CharacterName);
        Assert.Equal([2, 0], charCreateCopy.AppearanceOptions);

        using DropInventoryItem drop = new() { SlotIndex = 5, Quantity = 2, SequenceId = 9 };
        using DropInventoryItem dropCopy = DropInventoryItem.Deserialize(drop.Serialize());
        Assert.Equal(2, dropCopy.Quantity);

        using PickUpLoot pickup = new() { LootNetworkId = 9001UL };
        using PickUpLoot pickupCopy = PickUpLoot.Deserialize(pickup.Serialize());
        Assert.Equal(9001UL, pickupCopy.LootNetworkId);

        using SkillCastEvent cast = new()
        {
            CasterNetworkId = 55UL,
            AbilitySlot = 2,
            AimX = 40f,
            AimY = 60f,
        };
        using SkillCastEvent castCopy = SkillCastEvent.Deserialize(cast.Serialize());
        Assert.Equal((byte)2, castCopy.AbilitySlot);

        using EntityAttackPhaseEvent phase = new()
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
        using EntityAttackPhaseEvent phaseCopy = EntityAttackPhaseEvent.Deserialize(phase.Serialize());
        Assert.Equal(77UL, phaseCopy.NetworkId);
        Assert.Equal(AttackKind.Spell, phaseCopy.AttackKind);
        Assert.Equal(AttackPhase.Windup, phaseCopy.Phase);
        Assert.Equal(AttackAreaShape.Cone, phaseCopy.Shape);
        Assert.Equal(12.5f, phaseCopy.TargetX);
        Assert.Equal(-4f, phaseCopy.TargetY);
        Assert.Equal(0.8f, phaseCopy.DirectionY);
        Assert.Equal(42f, phaseCopy.AreaRadius);
        Assert.Equal(0.5f, phaseCopy.HalfAngleRadians);
        Assert.Equal((ushort)24, phaseCopy.PhaseDurationTicks);
        Assert.Equal(0.25f, phaseCopy.Progress);

        CharacterLook look = new(1, 0, [2, 3, 1, 2]);
        Assert.Equal((byte)4, look.OptionCount);
        Assert.Equal((byte)1, look.GetOption(2));
        Assert.Equal(new CharacterLook(1, 0, [2, 3, 1, 2]), look);

        using AllocatePoint alloc = new()
        {
            Kind = PointAllocationKind.Attribute,
            TargetId = (ushort)PrimaryAttributeId.MaxHealth,
            Amount = 100,
            SequenceId = 11,
        };
        using AllocatePoint allocCopy = AllocatePoint.Deserialize(alloc.Serialize());
        Assert.Equal(PointAllocationKind.Attribute, allocCopy.Kind);
        Assert.Equal((ushort)PrimaryAttributeId.MaxHealth, allocCopy.TargetId);
        Assert.Equal((ushort)100, allocCopy.Amount);
        Assert.Equal(11U, allocCopy.SequenceId);

        using SkillTrainingRequest trainReq = new()
        {
            NpcNetworkId = 88UL,
            SkillId = 3,
            Operation = SkillTrainingOp.SkipWithDiamonds,
            SequenceId = 12,
        };
        using SkillTrainingRequest trainCopy = SkillTrainingRequest.Deserialize(trainReq.Serialize());
        Assert.Equal(88UL, trainCopy.NpcNetworkId);
        Assert.Equal((ushort)3, trainCopy.SkillId);
        Assert.Equal(SkillTrainingOp.SkipWithDiamonds, trainCopy.Operation);
        Assert.Equal(12U, trainCopy.SequenceId);

        using PlayerStatsChangedEvent advStats = new()
        {
            Power = 5_000UL,
            Potential = 16_000UL,
            Traits = CharacterTraits.StarterLoadoutGranted,
            UnlockedSkillMask = CharacterSkillMask.Whirlwind | CharacterSkillMask.ArcaneNova,
            ProgressionBlob = new byte[] { 2, 3, 0, 0, 0, 0, 0, 0, 0, 1, 1, 0, 0, 2, 0, 1, 0, 2 },
            CooldownSkillIds = new ushort[] { 1 },
            CooldownRemainingSeconds = new float[] { 2.5f },
        };
        using PlayerStatsChangedEvent advStatsCopy = PlayerStatsChangedEvent.Deserialize(advStats.Serialize());
        Assert.Equal(5_000UL, advStatsCopy.Power);
        Assert.Equal(16_000UL, advStatsCopy.Potential);
        Assert.Equal(CharacterSkillMask.Whirlwind | CharacterSkillMask.ArcaneNova, advStatsCopy.UnlockedSkillMask);
        Assert.Equal(advStats.ProgressionBlob.ToArray(), advStatsCopy.ProgressionBlob.ToArray());
    }

    [Fact]
    public void PlayerDiedEvent_RoundTrip_PreservesCauseAndKiller()
    {
        using PlayerDiedEvent death = new()
        {
            Cause = DeathCause.Monster,
            KillerArchetypeId = 40,
        };
        using PlayerDiedEvent copy = PlayerDiedEvent.Deserialize(death.Serialize());

        Assert.Equal(DeathCause.Monster, copy.Cause);
        Assert.Equal((ushort)40, copy.KillerArchetypeId);

        using RespawnCharacter req = new() { Mode = RespawnMode.InPlaceWithDiamond };
        using RespawnCharacter reqCopy = RespawnCharacter.Deserialize(req.Serialize());
        Assert.Equal(RespawnMode.InPlaceWithDiamond, reqCopy.Mode);
    }

    [Fact]
    public void ItemDurabilityAlertEvent_RoundTrip_PreservesKindItemAndLevel()
    {
        using ItemDurabilityAlertEvent alert = new()
        {
            Kind = DurabilityAlertKind.Broke,
            ItemId = 18,
            UpgradeLevel = 7,
        };
        using ItemDurabilityAlertEvent copy = ItemDurabilityAlertEvent.Deserialize(alert.Serialize());

        Assert.Equal(DurabilityAlertKind.Broke, copy.Kind);
        Assert.Equal((ushort)18, copy.ItemId);
        Assert.Equal((byte)7, copy.UpgradeLevel);
        Assert.Equal((byte)1, (byte)DurabilityAlertKind.AboutToBreak);
        Assert.Equal((byte)2, (byte)DurabilityAlertKind.Broke);

        using ResetAttributes respec = new() { Reserved = 0 };
        using ResetAttributes respecCopy = ResetAttributes.Deserialize(respec.Serialize());
        Assert.Equal((byte)0, respecCopy.Reserved);
        Assert.Equal(EntityOpCode.ResetAttributes, ResetAttributes.StaticOpCode);
    }
}

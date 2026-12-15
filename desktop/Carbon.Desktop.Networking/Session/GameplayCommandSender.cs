// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using System.Threading.Tasks;
using Nalix.Abstractions.Networking.Datagrams;
using Nalix.Codec.Pooling;
using Carbon.Contracts.Entities;
using Carbon.Contracts.Entities.C2S;
using Carbon.Contracts.Items.C2S;
using Carbon.Contracts.Maps.C2S;
using Carbon.Maps.Building.Structures;

namespace Carbon.Desktop.Networking.Session;

/// <summary>
/// Builds the client's gameplay command packets (movement, attacks, inventory, building, progression) from the pool and
/// hands them to the session's transports. Each method leases one packet and returns it once the send finished.
/// </summary>
/// <param name="transport">The session's transports.</param>
internal sealed class GameplayCommandSender(IGameplayPacketTransport transport)
{
    private readonly IGameplayPacketTransport _transport = transport ?? throw new ArgumentNullException(nameof(transport));

    public async Task SendMoveInputAsync(uint tick, Vector2 moveDir, bool sprint, bool jump)
    {
        using PacketScope<EntityMoveInput> lease = PacketFactory<EntityMoveInput>.Acquire();
        EntityMoveInput p = lease.Value;
        p.ClientTick = tick;
        p.DirectionX = moveDir.X;
        p.DirectionY = moveDir.Y;
        p.Sprint = sprint;
        p.Jump = jump;
        await _transport.SendGameplayAsync(p, DeliveryMethod.UnreliableSequenced, channel: 1).ConfigureAwait(false);
    }

    public async Task SendAttackInputAsync(ulong targetNetId, Vector2 aimWorldPosition, byte abilitySlot)
    {
        using PacketScope<EntityAttackInput> lease = PacketFactory<EntityAttackInput>.Acquire();
        EntityAttackInput p = lease.Value;
        p.TargetNetworkId = targetNetId;
        p.AimX = aimWorldPosition.X;
        p.AimY = aimWorldPosition.Y;
        p.AbilitySlot = abilitySlot;
        await _transport.SendGameplayAsync(p, DeliveryMethod.ReliableUnordered, channel: 0).ConfigureAwait(false);
    }

    public async Task SendHotbarSlotAsync(byte slotIndex)
    {
        using PacketScope<SelectHotbarSlot> lease = PacketFactory<SelectHotbarSlot>.Acquire();
        lease.Value.SlotIndex = slotIndex;
        await _transport.SendTcpAsync(lease.Value).ConfigureAwait(false);
    }

    public async Task SendMoveInventorySlotAsync(ushort fromSlot, ushort toSlot, ushort expectedItemId, ushort seq)
    {
        using PacketScope<MoveInventorySlot> lease = PacketFactory<MoveInventorySlot>.Acquire();
        MoveInventorySlot p = lease.Value;
        p.FromSlot = fromSlot;
        p.ToSlot = toSlot;
        p.ExpectedItemId = expectedItemId;
        p.SequenceId = seq;
        await _transport.SendTcpAsync(p).ConfigureAwait(false);
    }

    public async Task SendDropInventoryItemAsync(ushort slotIndex, int quantity, ushort expectedItemId, ushort seq)
    {
        using PacketScope<DropInventoryItem> lease = PacketFactory<DropInventoryItem>.Acquire();
        DropInventoryItem p = lease.Value;
        p.SlotIndex = slotIndex;
        p.Quantity = quantity;
        p.ExpectedItemId = expectedItemId;
        p.SequenceId = seq;
        await _transport.SendTcpAsync(p).ConfigureAwait(false);
    }

    public async Task SendSplitInventorySlotAsync(ushort fromSlot, ushort toSlot, ushort quantity, ushort expectedItemId, ushort seq)
    {
        using PacketScope<SplitInventorySlot> lease = PacketFactory<SplitInventorySlot>.Acquire();
        SplitInventorySlot p = lease.Value;
        p.FromSlot = fromSlot;
        p.ToSlot = toSlot;
        p.Quantity = quantity;
        p.ExpectedItemId = expectedItemId;
        p.SequenceId = seq;
        await _transport.SendTcpAsync(p).ConfigureAwait(false);
    }

    public async Task SendSortInventoryAsync(ushort seq)
    {
        using PacketScope<SortInventory> lease = PacketFactory<SortInventory>.Acquire();
        lease.Value.SequenceId = seq;
        await _transport.SendTcpAsync(lease.Value).ConfigureAwait(false);
    }

    public async Task SendDestroyInventoryItemAsync(ushort slotIndex, int quantity, ushort expectedItemId, ushort seq)
    {
        using PacketScope<DestroyInventoryItem> lease = PacketFactory<DestroyInventoryItem>.Acquire();
        DestroyInventoryItem p = lease.Value;
        p.SlotIndex = slotIndex;
        p.Quantity = quantity;
        p.ExpectedItemId = expectedItemId;
        p.SequenceId = seq;
        await _transport.SendTcpAsync(p).ConfigureAwait(false);
    }

    public async Task SendCreativeSpawnItemAsync(ushort itemId, ushort quantity, ushort targetSlot, Carbon.Contracts.Items.CreativeInventoryOp operation)
    {
        using PacketScope<CreativeSpawnItem> lease = PacketFactory<CreativeSpawnItem>.Acquire();
        CreativeSpawnItem p = lease.Value;
        p.ItemId = itemId;
        p.Quantity = quantity;
        p.TargetSlot = targetSlot;
        p.Operation = operation;
        await _transport.SendTcpAsync(p).ConfigureAwait(false);
    }

    public async Task SendCreativeFlightRequestAsync(bool isFlying)
    {
        using PacketScope<CreativeFlightRequest> lease = PacketFactory<CreativeFlightRequest>.Acquire();
        lease.Value.IsFlying = isFlying;
        await _transport.SendTcpAsync(lease.Value).ConfigureAwait(false);
    }

    public async Task SendStructureDemolishAsync(int tileX, int tileY)
    {
        using PacketScope<MapStructureDemolish> lease = PacketFactory<MapStructureDemolish>.Acquire();
        MapStructureDemolish p = lease.Value;
        p.TileX = tileX;
        p.TileY = tileY;
        await _transport.SendTcpAsync(p).ConfigureAwait(false);
    }

    public async Task SendAllocatePointAsync(PointAllocationKind kind, ushort targetId, ushort amount)
    {
        using PacketScope<EntityAllocatePoint> lease = PacketFactory<EntityAllocatePoint>.Acquire();
        EntityAllocatePoint p = lease.Value;
        p.Kind = kind;
        p.TargetId = targetId;
        p.Amount = amount;
        await _transport.SendTcpAsync(p).ConfigureAwait(false);
    }

    public async Task SendCharacterRespecAsync()
    {
        using PacketScope<CharacterRespecRequest> lease = PacketFactory<CharacterRespecRequest>.Acquire();
        CharacterRespecRequest p = lease.Value;
        p.Reserved = 0;
        await _transport.SendTcpAsync(p).ConfigureAwait(false);
    }

    public async Task SendSkillTrainingAsync(ulong npcNetworkId, ushort skillId, SkillTrainingOp operation)
    {
        using PacketScope<SkillTrainingRequest> lease = PacketFactory<SkillTrainingRequest>.Acquire();
        SkillTrainingRequest p = lease.Value;
        p.NpcNetworkId = npcNetworkId;
        p.SkillId = skillId;
        p.Operation = operation;
        await _transport.SendTcpAsync(p).ConfigureAwait(false);
    }

    public async Task SendEquipSkillAsync(byte slotIndex, ushort skillId)
    {
        using PacketScope<EntityEquipSkill> lease = PacketFactory<EntityEquipSkill>.Acquire();
        EntityEquipSkill p = lease.Value;
        p.SlotIndex = slotIndex;
        p.SkillId = skillId;
        await _transport.SendTcpAsync(p).ConfigureAwait(false);
    }

    public async Task SendRestRequestAsync(bool rest)
    {
        using PacketScope<EntityRestRequest> lease = PacketFactory<EntityRestRequest>.Acquire();
        lease.Value.Rest = rest;
        await _transport.SendTcpAsync(lease.Value).ConfigureAwait(false);
    }

    public async Task SendPickupLootAsync(ulong lootNetworkId)
    {
        using PacketScope<EntityPickupLoot> lease = PacketFactory<EntityPickupLoot>.Acquire();
        lease.Value.LootNetworkId = lootNetworkId;
        await _transport.SendTcpAsync(lease.Value).ConfigureAwait(false);
    }

    public async Task SendCraftItemAsync(ushort recipeId, ushort quantity)
    {
        using PacketScope<CraftItem> lease = PacketFactory<CraftItem>.Acquire();
        CraftItem p = lease.Value;
        p.RecipeId = recipeId;
        p.Quantity = quantity;
        await _transport.SendTcpAsync(p).ConfigureAwait(false);
    }

    public async Task SendPropHarvestAsync(int tileX, int tileY)
    {
        using PacketScope<MapPropHarvest> lease = PacketFactory<MapPropHarvest>.Acquire();
        MapPropHarvest p = lease.Value;
        p.TileX = tileX;
        p.TileY = tileY;
        await _transport.SendTcpAsync(p).ConfigureAwait(false);
    }

    public async Task SendStructurePlaceAsync(int tileX, int tileY, StructureKind structureType, StructureRotation rotation)
    {
        using PacketScope<MapStructurePlace> lease = PacketFactory<MapStructurePlace>.Acquire();
        MapStructurePlace p = lease.Value;
        p.TileX = tileX;
        p.TileY = tileY;
        p.StructureType = (byte)structureType;
        p.Rotation = (byte)rotation;
        await _transport.SendTcpAsync(p).ConfigureAwait(false);
    }

    public async Task SendStructurePlaceBatchAsync(int[] tileXs, int[] tileYs, StructureKind structureType, StructureRotation rotation)
    {
        using PacketScope<MapStructurePlaceBatch> lease = PacketFactory<MapStructurePlaceBatch>.Acquire();
        MapStructurePlaceBatch p = lease.Value;
        p.TileXs = tileXs;
        p.TileYs = tileYs;
        p.StructureType = (byte)structureType;
        p.Rotation = (byte)rotation;
        await _transport.SendTcpAsync(p).ConfigureAwait(false);
    }

    public async Task SendPortalInteractAsync(string targetWorldId, int portalTileX, int portalTileY)
    {
        using PacketScope<PortalInteract> lease = PacketFactory<PortalInteract>.Acquire();
        PortalInteract p = lease.Value;
        p.TargetWorldId = targetWorldId;
        p.PortalTileX = portalTileX;
        p.PortalTileY = portalTileY;
        await _transport.SendTcpAsync(p).ConfigureAwait(false);
    }

    public async Task SendDoorToggleAsync(int tileX, int tileY)
    {
        using PacketScope<MapDoorToggle> lease = PacketFactory<MapDoorToggle>.Acquire();
        MapDoorToggle p = lease.Value;
        p.TileX = tileX;
        p.TileY = tileY;
        await _transport.SendTcpAsync(p).ConfigureAwait(false);
    }

    public async Task SendStructureRepairAsync(int tileX, int tileY)
    {
        using PacketScope<MapStructureRepair> lease = PacketFactory<MapStructureRepair>.Acquire();
        MapStructureRepair p = lease.Value;
        p.TileX = tileX;
        p.TileY = tileY;
        await _transport.SendTcpAsync(p).ConfigureAwait(false);
    }

    public async Task SendStructureUninstallAsync(int tileX, int tileY)
    {
        using PacketScope<MapStructureUninstall> lease = PacketFactory<MapStructureUninstall>.Acquire();
        MapStructureUninstall p = lease.Value;
        p.TileX = tileX;
        p.TileY = tileY;
        await _transport.SendTcpAsync(p).ConfigureAwait(false);
    }

    public async Task SendRoofToggleAsync(int tileX, int tileY, bool noRoof)
    {
        using PacketScope<MapRoofToggle> lease = PacketFactory<MapRoofToggle>.Acquire();
        MapRoofToggle p = lease.Value;
        p.TileX = tileX;
        p.TileY = tileY;
        p.NoRoof = noRoof;
        await _transport.SendTcpAsync(p).ConfigureAwait(false);
    }

    public async Task SendBuildPermissionUpdateAsync(string targetCharacterName, bool allow)
    {
        using PacketScope<MapBuildPermissionUpdate> lease = PacketFactory<MapBuildPermissionUpdate>.Acquire();
        MapBuildPermissionUpdate p = lease.Value;
        p.TargetCharacterName = targetCharacterName;
        p.Allow = allow;
        await _transport.SendTcpAsync(p).ConfigureAwait(false);
    }
}

// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using System.Threading.Tasks;
using Carbon.Contracts.Entities;
using Carbon.Contracts.Entities.C2S;
using Carbon.Contracts.Items.C2S;
using Carbon.Contracts.Maps.C2S;
using Carbon.Maps.Building.Structures;
using Nalix.Abstractions.Networking.Datagrams;
using Nalix.Codec.Pooling;

namespace Carbon.Desktop.Networking.Session;

/// <summary>
/// Leases pooled C2S packets via <see cref="PacketFactory{TPacket}"/>, populates payloads, and dispatches them
/// through <see cref="MultiplayerSession"/> transport methods.
/// </summary>
internal static class SessionPacketSender
{
    public static async Task DispatchMoveInputAsync(MultiplayerSession session, uint tick, Vector2 moveDir, bool sprint, bool jump)
    {
        using PacketScope<EntityMoveInput> lease = PacketFactory<EntityMoveInput>.Acquire();
        EntityMoveInput p = lease.Value;
        p.ClientTick = tick;
        p.DirectionX = moveDir.X;
        p.DirectionY = moveDir.Y;
        p.Sprint = sprint;
        p.Jump = jump;
        await session.SendGameplayPacketAsync(p, DeliveryMethod.UnreliableSequenced, channel: 1).ConfigureAwait(false);
    }

    public static async Task DispatchAttackInputAsync(MultiplayerSession session, ulong targetNetId, Vector2 aimWorldPosition, byte abilitySlot)
    {
        using PacketScope<EntityAttackInput> lease = PacketFactory<EntityAttackInput>.Acquire();
        EntityAttackInput p = lease.Value;
        p.TargetNetworkId = targetNetId;
        p.AimX = aimWorldPosition.X;
        p.AimY = aimWorldPosition.Y;
        p.AbilitySlot = abilitySlot;
        await session.SendGameplayPacketAsync(p, DeliveryMethod.ReliableUnordered, channel: 0).ConfigureAwait(false);
    }

    public static async Task DispatchHotbarSlotAsync(MultiplayerSession session, byte slotIndex)
    {
        using PacketScope<SelectHotbarSlot> lease = PacketFactory<SelectHotbarSlot>.Acquire();
        lease.Value.SlotIndex = slotIndex;
        await session.SendTcpPacketAsync(lease.Value).ConfigureAwait(false);
    }

    public static async Task DispatchMoveInventorySlotAsync(MultiplayerSession session, ushort fromSlot, ushort toSlot, ushort expectedItemId, ushort seq)
    {
        using PacketScope<MoveInventorySlot> lease = PacketFactory<MoveInventorySlot>.Acquire();
        MoveInventorySlot p = lease.Value;
        p.FromSlot = fromSlot;
        p.ToSlot = toSlot;
        p.ExpectedItemId = expectedItemId;
        p.SequenceId = seq;
        await session.SendTcpPacketAsync(p).ConfigureAwait(false);
    }

    public static async Task DispatchDropInventoryItemAsync(MultiplayerSession session, ushort slotIndex, int quantity, ushort expectedItemId, ushort seq)
    {
        using PacketScope<DropInventoryItem> lease = PacketFactory<DropInventoryItem>.Acquire();
        DropInventoryItem p = lease.Value;
        p.SlotIndex = slotIndex;
        p.Quantity = quantity;
        p.ExpectedItemId = expectedItemId;
        p.SequenceId = seq;
        await session.SendTcpPacketAsync(p).ConfigureAwait(false);
    }

    public static async Task DispatchSplitInventorySlotAsync(MultiplayerSession session, ushort fromSlot, ushort toSlot, ushort quantity, ushort expectedItemId, ushort seq)
    {
        using PacketScope<SplitInventorySlot> lease = PacketFactory<SplitInventorySlot>.Acquire();
        SplitInventorySlot p = lease.Value;
        p.FromSlot = fromSlot;
        p.ToSlot = toSlot;
        p.Quantity = quantity;
        p.ExpectedItemId = expectedItemId;
        p.SequenceId = seq;
        await session.SendTcpPacketAsync(p).ConfigureAwait(false);
    }

    public static async Task DispatchSortInventoryAsync(MultiplayerSession session, ushort seq)
    {
        using PacketScope<SortInventory> lease = PacketFactory<SortInventory>.Acquire();
        lease.Value.SequenceId = seq;
        await session.SendTcpPacketAsync(lease.Value).ConfigureAwait(false);
    }

    public static async Task DispatchDestroyInventoryItemAsync(MultiplayerSession session, ushort slotIndex, int quantity, ushort expectedItemId, ushort seq)
    {
        using PacketScope<DestroyInventoryItem> lease = PacketFactory<DestroyInventoryItem>.Acquire();
        DestroyInventoryItem p = lease.Value;
        p.SlotIndex = slotIndex;
        p.Quantity = quantity;
        p.ExpectedItemId = expectedItemId;
        p.SequenceId = seq;
        await session.SendTcpPacketAsync(p).ConfigureAwait(false);
    }

    public static async Task DispatchStructureDemolishAsync(MultiplayerSession session, int tileX, int tileY)
    {
        using PacketScope<MapStructureDemolish> lease = PacketFactory<MapStructureDemolish>.Acquire();
        MapStructureDemolish p = lease.Value;
        p.TileX = tileX;
        p.TileY = tileY;
        await session.SendTcpPacketAsync(p).ConfigureAwait(false);
    }

    public static async Task DispatchAllocatePointAsync(MultiplayerSession session, PointAllocationKind kind, ushort targetId, byte amount)
    {
        using PacketScope<EntityAllocatePoint> lease = PacketFactory<EntityAllocatePoint>.Acquire();
        EntityAllocatePoint p = lease.Value;
        p.Kind = kind;
        p.TargetId = targetId;
        p.Amount = amount;
        await session.SendTcpPacketAsync(p).ConfigureAwait(false);
    }

    public static async Task DispatchEquipSkillAsync(MultiplayerSession session, byte slotIndex, ushort skillId)
    {
        using PacketScope<EntityEquipSkill> lease = PacketFactory<EntityEquipSkill>.Acquire();
        EntityEquipSkill p = lease.Value;
        p.SlotIndex = slotIndex;
        p.SkillId = skillId;
        await session.SendTcpPacketAsync(p).ConfigureAwait(false);
    }

    public static async Task DispatchRestRequestAsync(MultiplayerSession session, bool rest)
    {
        using PacketScope<EntityRestRequest> lease = PacketFactory<EntityRestRequest>.Acquire();
        lease.Value.Rest = rest;
        await session.SendTcpPacketAsync(lease.Value).ConfigureAwait(false);
    }

    public static async Task DispatchPickupLootAsync(MultiplayerSession session, ulong lootNetworkId)
    {
        using PacketScope<EntityPickupLoot> lease = PacketFactory<EntityPickupLoot>.Acquire();
        lease.Value.LootNetworkId = lootNetworkId;
        await session.SendTcpPacketAsync(lease.Value).ConfigureAwait(false);
    }

    public static async Task DispatchCraftItemAsync(MultiplayerSession session, ushort recipeId, ushort quantity)
    {
        using PacketScope<CraftItem> lease = PacketFactory<CraftItem>.Acquire();
        CraftItem p = lease.Value;
        p.RecipeId = recipeId;
        p.Quantity = quantity;
        await session.SendTcpPacketAsync(p).ConfigureAwait(false);
    }

    public static async Task DispatchPropHarvestAsync(MultiplayerSession session, int tileX, int tileY)
    {
        using PacketScope<MapPropHarvest> lease = PacketFactory<MapPropHarvest>.Acquire();
        MapPropHarvest p = lease.Value;
        p.TileX = tileX;
        p.TileY = tileY;
        await session.SendTcpPacketAsync(p).ConfigureAwait(false);
    }

    public static async Task DispatchStructurePlaceAsync(MultiplayerSession session, int tileX, int tileY, StructureType structureType, StructureRotation rotation)
    {
        using PacketScope<MapStructurePlace> lease = PacketFactory<MapStructurePlace>.Acquire();
        MapStructurePlace p = lease.Value;
        p.TileX = tileX;
        p.TileY = tileY;
        p.StructureType = (byte)structureType;
        p.Rotation = (byte)rotation;
        await session.SendTcpPacketAsync(p).ConfigureAwait(false);
    }

    public static async Task DispatchStructurePlaceBatchAsync(MultiplayerSession session, int[] tileXs, int[] tileYs, StructureType structureType, StructureRotation rotation)
    {
        using PacketScope<MapStructurePlaceBatch> lease = PacketFactory<MapStructurePlaceBatch>.Acquire();
        MapStructurePlaceBatch p = lease.Value;
        p.TileXs = tileXs;
        p.TileYs = tileYs;
        p.StructureType = (byte)structureType;
        p.Rotation = (byte)rotation;
        await session.SendTcpPacketAsync(p).ConfigureAwait(false);
    }

    public static async Task DispatchPortalInteractAsync(MultiplayerSession session, string targetWorldId, int portalTileX, int portalTileY)
    {
        using PacketScope<PortalInteract> lease = PacketFactory<PortalInteract>.Acquire();
        PortalInteract p = lease.Value;
        p.TargetWorldId = targetWorldId;
        p.PortalTileX = portalTileX;
        p.PortalTileY = portalTileY;
        await session.SendTcpPacketAsync(p).ConfigureAwait(false);
    }

    public static async Task DispatchDoorToggleAsync(MultiplayerSession session, int tileX, int tileY)
    {
        using PacketScope<MapDoorToggle> lease = PacketFactory<MapDoorToggle>.Acquire();
        MapDoorToggle p = lease.Value;
        p.TileX = tileX;
        p.TileY = tileY;
        await session.SendTcpPacketAsync(p).ConfigureAwait(false);
    }

    public static async Task DispatchStructureRepairAsync(MultiplayerSession session, int tileX, int tileY)
    {
        using PacketScope<MapStructureRepair> lease = PacketFactory<MapStructureRepair>.Acquire();
        MapStructureRepair p = lease.Value;
        p.TileX = tileX;
        p.TileY = tileY;
        await session.SendTcpPacketAsync(p).ConfigureAwait(false);
    }

    public static async Task DispatchStructureUninstallAsync(MultiplayerSession session, int tileX, int tileY)
    {
        using PacketScope<MapStructureUninstall> lease = PacketFactory<MapStructureUninstall>.Acquire();
        MapStructureUninstall p = lease.Value;
        p.TileX = tileX;
        p.TileY = tileY;
        await session.SendTcpPacketAsync(p).ConfigureAwait(false);
    }

    public static async Task DispatchRoofToggleAsync(MultiplayerSession session, int tileX, int tileY, bool noRoof)
    {
        using PacketScope<MapRoofToggle> lease = PacketFactory<MapRoofToggle>.Acquire();
        MapRoofToggle p = lease.Value;
        p.TileX = tileX;
        p.TileY = tileY;
        p.NoRoof = noRoof;
        await session.SendTcpPacketAsync(p).ConfigureAwait(false);
    }

    public static async Task DispatchBuildPermissionUpdateAsync(MultiplayerSession session, string targetCharacterName, bool allow)
    {
        using PacketScope<MapBuildPermissionUpdate> lease = PacketFactory<MapBuildPermissionUpdate>.Acquire();
        MapBuildPermissionUpdate p = lease.Value;
        p.TargetCharacterName = targetCharacterName;
        p.Allow = allow;
        await session.SendTcpPacketAsync(p).ConfigureAwait(false);
    }
}

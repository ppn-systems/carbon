// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using System.Threading.Tasks;
using Carbon.Contracts.Entities;
using Nalix.Abstractions.Networking.Datagrams;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Codec.DataFrames;

namespace Carbon.Desktop.Networking.Session;

public sealed partial class MultiplayerSession : IGameplayPacketTransport
{
    /// <inheritdoc/>
    public bool TryTriggerPrimaryAction(Vector2 aimWorldPosition, out (int ChunkX, int ChunkY) invalidatedChunk) =>
        _actions.TryTriggerPrimaryAction(aimWorldPosition, out invalidatedChunk);

    /// <inheritdoc/>
    public bool TryCastSkill(ushort skillId, Vector2 aimWorldPosition) =>
        _actions.TryCastSkill(skillId, aimWorldPosition);

    /// <inheritdoc/>
    public bool TryHarvestNearbyProp(out (int ChunkX, int ChunkY) modifiedChunk) =>
        _actions.TryHarvestNearbyProp(out modifiedChunk);

    /// <inheritdoc/>
    public bool TryPickupLoot(ulong lootNetworkId)
    {
        lock (_world.Gate)
        {
            _refusals.CheckPickup(_remotes.Views, lootNetworkId, _inventory.Container, _gameData.Items);
        }

        return _actions.TryPickupLoot(lootNetworkId);
    }

    /// <inheritdoc/>
    public bool TryAllocateCharacterPoint(PointAllocationKind kind, ushort targetId, ushort amount = 1) =>
        _growth.TryAllocateCharacterPoint(kind, targetId, amount);

    /// <inheritdoc/>
    public bool TryRespecAttributes() =>
        _growth.TryRespecAttributes();

    /// <inheritdoc/>
    public bool TrySkillTraining(ulong npcNetworkId, ushort skillId, SkillTrainingOp operation) =>
        _growth.TrySkillTraining(npcNetworkId, skillId, operation);

    /// <inheritdoc/>
    public bool TryEquipSkillSlot(byte slotIndex, ushort skillId) =>
        _growth.TryEquipSkillSlot(slotIndex, skillId);

    /// <inheritdoc/>
    public bool TryToggleRest() =>
        _growth.TryToggleRest();

    /// <inheritdoc/>
    public void SelectHotbarSlot(byte slotIndex) => _inventory.SelectHotbarSlot(slotIndex);

    /// <inheritdoc/>
    public bool TryMoveInventorySlot(ushort fromSlot, ushort toSlot) => _inventory.TryMoveInventorySlot(fromSlot, toSlot);

    /// <inheritdoc/>
    public bool TryQuickMoveInventorySlot(ushort slotIndex) => _inventory.TryQuickMoveInventorySlot(slotIndex);

    /// <inheritdoc/>
    public bool TryDropInventoryItem(ushort slotIndex, int quantity) => _inventory.TryDropInventoryItem(slotIndex, quantity);

    /// <inheritdoc/>
    public bool TrySplitInventorySlot(ushort fromSlot, int quantity) => _inventory.TrySplitInventorySlot(fromSlot, quantity);

    /// <inheritdoc/>
    public bool TrySortInventory() => _inventory.TrySortInventory();

    /// <inheritdoc/>
    public bool TryDestroyInventoryItem(ushort slotIndex, int quantity) => _inventory.TryDestroyInventoryItem(slotIndex, quantity);

    /// <inheritdoc/>
    public bool TryCreativeSpawnItem(ushort itemId, ushort quantity, ushort targetSlot, Carbon.Contracts.Items.CreativeInventoryOp operation) => _inventory.TryCreativeSpawnItem(itemId, quantity, targetSlot, operation);

    /// <inheritdoc/>
    public bool TryCraftRecipe(ushort recipeId, ushort quantity = 1) => _inventory.TryCraftRecipe(recipeId, quantity);

    /// <inheritdoc/>
    public bool TrySetCreativeFlight(bool isFlying)
    {
        if (!this.IsReady || _connection.Tcp is not { IsConnected: true })
        {
            return false;
        }

        lock (_world.Gate)
        {
            if ((_local.Traits & Carbon.Contracts.Common.CharacterTraits.CreativeMode) == 0)
            {
                return false;
            }

            _local.SetCreativeFlightOptimistic(isFlying);
            _locomotion.SyncCreativePhysicsLocked();
        }

        _ = _commands.SendCreativeFlightRequestAsync(isFlying);
        return true;
    }

    /// <inheritdoc/>
    public void DrainChangedChunks(List<(int ChunkX, int ChunkY)> maps, List<(int ChunkX, int ChunkY)> meshes)
    {
        ArgumentNullException.ThrowIfNull(maps);
        ArgumentNullException.ThrowIfNull(meshes);
        lock (_world.Gate)
        {
            maps.AddRange(_world.ChangedMapChunks);
            meshes.AddRange(_world.ChangedMeshChunks);
            _world.ChangedMapChunks.Clear();
            _world.ChangedMeshChunks.Clear();
        }
    }

    /// <inheritdoc/>
    public void DrainDirtyChunks(List<(int ChunkX, int ChunkY)> destination)
    {
        ArgumentNullException.ThrowIfNull(destination);
        lock (_world.Gate)
        {
            for (int i = 0; i < _world.DirtyChunks.Count; i++)
            {
                destination.Add(_world.DirtyChunks[i]);
            }

            _world.DirtyChunks.Clear();
        }
    }

    /// <summary>Requests boarding a world portal or Skyhaven airship/balloon dock (ADR-050).</summary>
    public Task RequestPortalInteractAsync(string targetWorldId, int portalTileX, int portalTileY) =>
        _commands.SendPortalInteractAsync(targetWorldId, portalTileX, portalTileY);

    private ValueTask SendGameplayPacketAsync<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] TPacket>(
        TPacket packet,
        DeliveryMethod deliveryMethod,
        byte channel)
        where TPacket : PacketBase<TPacket>, IPacketStaticOpcode, new() =>
        _connection.SendGameplayPacketAsync(packet, deliveryMethod, channel);

    private ValueTask SendTcpPacketAsync<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] TPacket>(TPacket packet)
        where TPacket : PacketBase<TPacket>, IPacketStaticOpcode, new() =>
        _connection.SendTcpPacketAsync(packet);

    /// <inheritdoc/>
    ValueTask IGameplayPacketTransport.SendTcpAsync<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] TPacket>(TPacket packet) => this.SendTcpPacketAsync(packet);

    /// <inheritdoc/>
    ValueTask IGameplayPacketTransport.SendGameplayAsync<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] TPacket>(TPacket packet, DeliveryMethod deliveryMethod, byte channel) =>
        this.SendGameplayPacketAsync(packet, deliveryMethod, channel);
}

// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using System.Threading.Tasks;
using Carbon.Contracts.Entities;
using Carbon.Desktop.Abstractions.World;

namespace Carbon.Desktop.Networking.Session;

public sealed partial class MultiplayerSession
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
            _refusals.CheckPickup(_pictures.Views, lootNetworkId, _bag.Container, _gameData.Items);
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
    public IBagRequests Bag => _bagRequests;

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
    public void DrainChangedChunks(List<(int ChunkX, int ChunkY)> maps, List<(int ChunkX, int ChunkY)> meshes, List<(int ChunkX, int ChunkY)> tiles)
    {
        ArgumentNullException.ThrowIfNull(maps);
        ArgumentNullException.ThrowIfNull(meshes);
        ArgumentNullException.ThrowIfNull(tiles);
        lock (_world.Gate)
        {
            maps.AddRange(_world.ChangedMapChunks);
            meshes.AddRange(_world.ChangedMeshChunks);
            tiles.AddRange(_world.ChangedTileChunks);
            _world.ChangedMapChunks.Clear();
            _world.ChangedMeshChunks.Clear();
            _world.ChangedTileChunks.Clear();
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
}

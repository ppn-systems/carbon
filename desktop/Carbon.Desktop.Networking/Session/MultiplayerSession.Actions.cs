// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using System.Threading.Tasks;
using Carbon.Desktop.Abstractions.World;

namespace Carbon.Desktop.Networking.Session;

public sealed partial class MultiplayerSession
{
    /// <inheritdoc/>
    public bool TryTriggerPrimaryAction(Vector2 aimWorldPosition) => _hand.TryAct(aimWorldPosition);

    /// <inheritdoc/>
    public bool TryCastSkill(ushort skillId, Vector2 aimWorldPosition) =>
        _skillCast.TryCast(skillId, aimWorldPosition);

    /// <inheritdoc/>
    public bool TryHarvestNearbyProp() => _gathering.TryHarvest();

    /// <inheritdoc/>
    public bool TryPickupLoot(ulong lootNetworkId)
    {
        lock (_world.Gate)
        {
            _refusals.CheckPickup(_pictures.Views, lootNetworkId, _bag.Container, _gameData.Items);
        }

        return _gathering.TryPickup(lootNetworkId);
    }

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
            if (!_local.Growth.IsCreative)
            {
                return false;
            }

            _local.Growth.SetCreativeFlightOptimistic(isFlying);
            _locomotion.SyncCreativePhysicsLocked();
        }

        _ = _commands.SendCreativeFlightRequestAsync(isFlying);
        return true;
    }

    /// <summary>Requests boarding a world portal or Skyhaven airship/balloon dock (ADR-050).</summary>
    public Task RequestPortalInteractAsync(string targetWorldId, int portalTileX, int portalTileY) =>
        _commands.SendPortalInteractAsync(targetWorldId, portalTileX, portalTileY);
}

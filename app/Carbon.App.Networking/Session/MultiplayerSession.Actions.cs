// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using System.Threading.Tasks;
using Carbon.App.Abstractions.World.Ports;

namespace Carbon.App.Networking.Session;

public sealed partial class MultiplayerSession
{
    // What the server would not take from one who is down is not predicted or sent.
    private bool IsDown => _parts.Services.Death.IsDown;

    /// <inheritdoc/>
    public bool TryTriggerPrimaryAction(Vector2 aimWorldPosition) => _parts.Hero.Hand.TryAct(aimWorldPosition);

    /// <inheritdoc/>
    public bool TryCastSkill(ushort skillId, Vector2 aimWorldPosition) =>
        !this.IsDown && _parts.Hero.SkillCast.TryCast(skillId, aimWorldPosition);

    /// <inheritdoc/>
    public bool TryHarvestNearbyProp() => !this.IsDown && _parts.Hero.Gathering.TryHarvest();

    /// <inheritdoc/>
    public bool TryPickupLoot(ulong lootNetworkId)
    {
        if (this.IsDown)
        {
            return false;
        }

        lock (_parts.Core.World.Gate)
        {
            _parts.Core.Refusals.CheckPickup(_parts.Scene.Pictures.Views, lootNetworkId, _parts.Carried.Bag.Container, _parts.Core.GameData.Items);
        }

        return _parts.Hero.Gathering.TryPickup(lootNetworkId);
    }

    /// <inheritdoc/>
    public IBagRequests Bag => _parts.Hero.BagRequests;

    /// <inheritdoc/>
    public bool TrySetCreativeFlight(bool isFlying) => !this.IsDown && _parts.Hero.CreativeFlight.TrySet(isFlying);

    /// <summary>Requests boarding a world portal or Skyhaven airship/balloon dock (ADR-050).</summary>
    public Task RequestPortalInteractAsync(string targetWorldId, int portalTileX, int portalTileY) =>
        this.IsDown ? Task.CompletedTask : _parts.Core.Commands.SendUsePortalAsync(targetWorldId, portalTileX, portalTileY);
}

// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;

namespace Carbon.Desktop.Abstractions.World.Ports;

/// <summary>What the hero is asked to do in the world: strike, harvest, cast, fly, pick up, aim and pass a portal. Each only asks: the server decides.</summary>
public interface IHeroRequests : IPortalRequests
{
    /// <summary>
    /// Executes primary attack, structure placement, tool harvest, or consumable action aimed toward
    /// <paramref name="aimWorldPosition"/>; <c>false</c> when nothing of it was sent but perhaps a fishing cast.
    /// </summary>
    bool TryTriggerPrimaryAction(Vector2 aimWorldPosition);

    /// <summary>Attempts to harvest or damage the nearest natural prop beside the local player.</summary>
    bool TryHarvestNearbyProp();

    /// <summary>Casts active skill <paramref name="skillId"/> toward <paramref name="aimWorldPosition"/>.</summary>
    bool TryCastSkill(ushort skillId, Vector2 aimWorldPosition);

    /// <summary>Requests toggling Creative Mode flight and terrain/entity no-clip (ADR-078).</summary>
    bool TrySetCreativeFlight(bool isFlying);

    /// <summary>
    /// Asks the server to pick up a ground loot drop. The caller picks the drop
    /// (<see cref="Exploration.InteractionTargeting.SelectNearest"/>); the server checks the range and the loot lock.
    /// </summary>
    bool TryPickupLoot(ulong lootNetworkId);

    /// <summary>Sets or clears the locked target network ID (<c>0</c> clears lock).</summary>
    void SetLockedTarget(ulong networkId);

    /// <summary>Selects or cycles the nearest alive hostile monster within <paramref name="maxRange"/> world units.</summary>
    bool CycleNearestHostileTarget(float maxRange = 340f);
}

// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Carbon.Abstractions.World;
using Carbon.Application.World.FastTravel;
using Carbon.Application.World.Hosting;
using Carbon.Application.World.LuckyWheel;
using Carbon.Application.World.Players;
using Carbon.Contracts.Common;
using Carbon.Items.Containers;
using Carbon.Maps.Building.Structures;

namespace Carbon.Application.World;

/// <summary>
/// The features that are classes of their own (ADR-111). The world creates them, calls them at its points of the tick,
/// forwards its ports to them and serves the narrow interfaces they ask for. They hold their own state.
/// </summary>
public sealed partial class AuthoritativeWorld :
    IWaystoneWorldEndpoint, IWorldClock, ICharacterChanges, IBagLocks, ISlotSender
{
    private readonly FastTravelService _fastTravel;
    private readonly LuckyWheelService _luckyWheel;

    // What the features ask of the world.

    ulong IWorldClock.CurrentTick => _currentTick;

    bool IWorldClock.IsDrainingCommands => _isTickDraining;

    void ICharacterChanges.MarkDirty(PlayerState state, bool inventoryChanged) => this.MarkCharacterDirtyLocked(state, inventoryChanged);

    void ISlotSender.SendSlots(ulong connectionId, ReadOnlySpan<(ushort SlotIndex, ItemSlot Slot)> slots) =>
        SendSlotsOutbound(_outboundSink, connectionId, slots);

    // Lucky wheel.

    /// <inheritdoc/>
    public ValueTask<LuckyWheelSpinReceipt> SubmitLuckyWheelSpinAsync(ulong connectionId, ulong npcNetworkId, byte spinCount) =>
        _luckyWheel.SubmitLuckyWheelSpinAsync(connectionId, npcNetworkId, spinCount);

    /// <inheritdoc cref="LuckyWheelService.TrySpinLuckyWheel"/>
    public LuckyWheelSpinReceipt TrySpinLuckyWheel(ulong connectionId, ulong npcNetworkId, byte spinCount) =>
        _luckyWheel.TrySpinLuckyWheel(connectionId, npcNetworkId, spinCount);

    private void DrainLuckyWheelSpinsLocked() => _luckyWheel.DrainSpinsLocked();

    private void FailPendingLuckyWheelSpins() => _luckyWheel.FailPendingSpins();

    // Fast travel.

    /// <inheritdoc/>
    string IWaystoneWorldEndpoint.Id => this.WorldId;

    /// <inheritdoc/>
    WorldKind IWaystoneWorldEndpoint.Kind => this.WorldKind;

    /// <summary>Gets the world spawn tile coordinate.</summary>
    public (int TileX, int TileY) SpawnTile => (
        (int)MathF.Floor(_chunkWorld.SpawnWorldPosition.X / this.TileSize),
        (int)MathF.Floor(_chunkWorld.SpawnWorldPosition.Y / this.TileSize));

    internal void SetHomeRecallCallback(Func<ulong, Task> callback) => _fastTravel.SetHomeRecallCallback(callback);

    /// <inheritdoc/>
    public bool TryFindOwnedBed(ulong ownerId, out int tileX, out int tileY) => _fastTravel.TryFindOwnedBed(ownerId, out tileX, out tileY);

    /// <inheritdoc/>
    public void CollectWaystones(ulong ownerId, List<(int TileX, int TileY)> results) => _fastTravel.CollectWaystones(ownerId, results);

    /// <summary>Gets the structure owner id for the player bound to <paramref name="connectionId"/>.</summary>
    public bool TryGetOwnerId(ulong connectionId, out ulong ownerId) => _fastTravel.TryGetOwnerId(connectionId, out ownerId);

    /// <inheritdoc cref="FastTravelService.IsNearStructureTile"/>
    public bool IsNearStructureTile(ulong connectionId, int tileX, int tileY, StructureKind expectedKind, float maxRadiusTiles = 4.5f) =>
        _fastTravel.IsNearStructureTile(connectionId, tileX, tileY, expectedKind, maxRadiusTiles);

    /// <inheritdoc cref="FastTravelService.TryValidateStructureAccess"/>
    public bool TryValidateStructureAccess(
        ulong connectionId,
        int tileX,
        int tileY,
        StructureKind expectedKind,
        out ulong ownerId,
        float maxRadiusTiles = 4.5f) =>
        _fastTravel.TryValidateStructureAccess(connectionId, tileX, tileY, expectedKind, out ownerId, maxRadiusTiles);

    private bool QueueHomeRecallLocked(PlayerState state) => _fastTravel.QueueHomeRecallLocked(state);

    private void DispatchHomeRecalls() => _fastTravel.Dispatch();
}

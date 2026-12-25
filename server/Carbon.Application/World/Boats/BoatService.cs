// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Hosting;
using Carbon.Application.World.Players;
using Carbon.Application.World.Replication;
using Carbon.Application.World.Replication.Messages;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Maps.Streaming;
using Carbon.Simulation.ECS.Systems;
using Carbon.Simulation.World;
using Carbon.Application.World.Actions;

namespace Carbon.Application.World.Boats;

/// <summary>
/// Boats (ADR-094). Whether a player is on board is derived from the server's own selected hotbar slot and the depth
/// under them, never from anything the client says. Called only under the world lock.
/// </summary>
internal sealed class BoatService
{
    private const float BoatWearPeriodSeconds = 60f;

    private readonly WorldSimulation _simulation;
    private readonly ChunkWorld2D _chunkWorld;
    private readonly OutboundTickBuffer _outbound;
    private readonly WorldTables _tables;
    private readonly EquipmentWearService _wear;

    public BoatService(
        WorldSimulation simulation,
        ChunkWorld2D chunkWorld,
        OutboundTickBuffer outbound,
        WorldTables tables,
        EquipmentWearService wear)
    {
        _simulation = simulation;
        _chunkWorld = chunkWorld;
        _outbound = outbound;
        _tables = tables;
        _wear = wear;
    }

    // The speed of the held boat; 0 for a player who holds none or cannot use one.
    public float HullSpeedLocked(PlayerState state) =>
        state.IsDead || state.IsCreativeFlying
            ? 0f
            : BoatRules.HullSpeedOf(_tables.ItemRules, state.Inventory, state.Session.SelectedHotbarSlot);

    public bool IsAboardLocked(PlayerState state) =>
        _simulation.Entities.HasTransform(state.Entity) &&
        MovementSystem.IsAfloat(this.HullSpeedLocked(state), _simulation.Entities.GetTransform(state.Entity).Position, _chunkWorld);

    // One tick under way: every full minute of sailing wears the boat.
    public void StepBoatWearLocked(PlayerState state, float dt)
    {
        state.BoatMovingSeconds += dt;
        if (state.BoatMovingSeconds >= BoatWearPeriodSeconds)
        {
            state.BoatMovingSeconds -= BoatWearPeriodSeconds;
            this.WearBoatLocked(state, _chunkWorld.WaterRules.BoatWearPerMinute);
        }
    }

    // A broken boat leaves its sailor where they are, swimming (ADR-035).
    public void WearBoatLocked(PlayerState state, float loss)
    {
        ItemSlot held = state.Inventory.GetSlot(state.Session.SelectedHotbarSlot);
        if (_wear.WearActiveTool(state, in held, loss, out ItemSlot worn))
        {
            _outbound.Pending.SlotChanges.Add(new OutboundSlotChange(state.Session.ConnectionId, state.Session.SelectedHotbarSlot, worn));
        }
    }
}

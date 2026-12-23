// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Players;
using Carbon.Application.World.Replication.Messages;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Simulation.ECS.Systems;

namespace Carbon.Application.World;

/// <summary>
/// Boats (ADR-094). Whether a player is on board is derived from the server's own selected hotbar slot and the depth
/// under them, never from anything the client says. Called only under the world lock.
/// </summary>
public sealed partial class AuthoritativeWorld
{
    private const float BoatWearPeriodSeconds = 60f;

    // The speed of the held boat; 0 for a player who holds none or cannot use one.
    private float HullSpeedLocked(PlayerState state) =>
        state.IsDead || state.IsCreativeFlying
            ? 0f
            : BoatRules.HullSpeedOf(_itemRules, state.Inventory, state.Session.SelectedHotbarSlot);

    private bool IsAboardLocked(PlayerState state) =>
        _simulation.Entities.HasTransform(state.Entity) &&
        MovementSystem.IsAfloat(this.HullSpeedLocked(state), _simulation.Entities.GetTransform(state.Entity).Position, _chunkWorld);

    // One tick under way: every full minute of sailing wears the boat.
    private void StepBoatWearLocked(PlayerState state, float dt)
    {
        state.BoatMovingSeconds += dt;
        if (state.BoatMovingSeconds >= BoatWearPeriodSeconds)
        {
            state.BoatMovingSeconds -= BoatWearPeriodSeconds;
            this.WearBoatLocked(state, _chunkWorld.WaterRules.BoatWearPerMinute);
        }
    }

    // A broken boat leaves its sailor where they are, swimming (ADR-035).
    private void WearBoatLocked(PlayerState state, float loss)
    {
        ItemSlot held = state.Inventory.GetSlot(state.Session.SelectedHotbarSlot);
        if (this.DegradeActiveSlotDurabilityLocked(state, in held, loss, out ItemSlot worn))
        {
            _outbound.Pending.SlotChanges.Add(new OutboundSlotChange(state.Session.ConnectionId, state.Session.SelectedHotbarSlot, worn));
        }
    }
}

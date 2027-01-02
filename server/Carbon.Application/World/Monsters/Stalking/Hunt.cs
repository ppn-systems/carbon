// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Players;
using Carbon.Simulation.ECS;

namespace Carbon.Application.World.Monsters.Stalking;

/// <summary>
/// What the world remembers of one character and the one that follows (ADR-231). Kept by character, so that a reconnect
/// finds the same record and nobody ever has two; nothing of it is stored.
/// </summary>
internal sealed class Hunt
{
    public PlayerState? Player { get; set; }

    // The tick the player was last among the living of this world.
    public ulong SeenTick { get; set; }

    public Entity Stalker { get; set; }

    public HuntPhase Phase { get; set; }

    // How long the player has been alone and far out.
    public float FarSeconds { get; set; }

    public ulong PausedUntilTick { get; set; }

    // How long it still follows before it does anything.
    public float FollowSeconds { get; set; }

    // How long the phase has lasted.
    public float PhaseSeconds { get; set; }

    // How long it has been out.
    public float Age { get; set; }

    public bool HasSeen { get; set; }

    // It came nearer once already: it does not decide again whether to go away.
    public bool HasSunkLight { get; set; }

    public bool HasFled { get; set; }

    public float HealthAtSign { get; set; }
}

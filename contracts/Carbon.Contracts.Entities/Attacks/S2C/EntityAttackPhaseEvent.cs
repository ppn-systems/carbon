// Copyright (c) 2026 PPN Systems. All rights reserved.

using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Entities.Attacks.S2C;

/// <summary>
/// Announces that an entity's server-authoritative attack entered a new phase. Clients animate from it and draw
/// telegraphs; they never resolve damage (hits arrive as <see cref="CombatHitEvent"/>). One packet is sent per phase start,
/// not per tick: clients advance the phase locally over <see cref="PhaseDurationTicks"/>. An attack that stops following
/// its target during the wind-up sends the running wind-up once more, with its final aim; a client keeps its clock and
/// takes only target and direction.
/// See <c>docs/adr/ADR-013-entity-attack-phase-packet.md</c> and <c>docs/adr/ADR-158-a-blow-is-told-before-it-lands.md</c>.
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class EntityAttackPhaseEvent : PacketBase<EntityAttackPhaseEvent>, IPacketStaticOpcode
{
    /// <inheritdoc/>
    public static ushort StaticOpCode => EntityOpCode.EntityAttackPhaseEvent;

    /// <summary>Network entity ID of the attacker.</summary>
    [SerializeOrder(0)]
    public ulong NetworkId { get; set; }

    /// <summary>Attack kind.</summary>
    [SerializeOrder(1)]
    public AttackKind AttackKind { get; set; }

    /// <summary>Phase that starts.</summary>
    [SerializeOrder(2)]
    public AttackPhase Phase { get; set; }

    /// <summary>Telegraph shape.</summary>
    [SerializeOrder(3)]
    public AttackAreaShape Shape { get; set; }

    /// <summary>Locked target / aim / landing point X.</summary>
    [SerializeOrder(4)]
    public float TargetX { get; set; }

    /// <summary>Locked target / aim / landing point Y.</summary>
    [SerializeOrder(5)]
    public float TargetY { get; set; }

    /// <summary>Normalized facing direction X.</summary>
    [SerializeOrder(6)]
    public float DirectionX { get; set; }

    /// <summary>Normalized facing direction Y.</summary>
    [SerializeOrder(7)]
    public float DirectionY { get; set; }

    /// <summary>Telegraph / reach radius in world units.</summary>
    [SerializeOrder(8)]
    public float AreaRadius { get; set; }

    /// <summary>
    /// Half-angle of a cone or arc in radians; pi for a melee slam that strikes all round, and half the fan of a volley
    /// (0 for a single shot).
    /// </summary>
    [SerializeOrder(9)]
    public float HalfAngleRadians { get; set; }

    /// <summary>Duration of the phase in server ticks.</summary>
    [SerializeOrder(10)]
    public ushort PhaseDurationTicks { get; set; }

    /// <summary>
    /// Normalized progress <c>[0, 1]</c> through the whole attack when this phase starts. When the aim of a running
    /// wind-up is said again, the share of that wind-up already gone (ADR-158 D2).
    /// </summary>
    [SerializeOrder(11)]
    public float Progress { get; set; }

    /// <summary>Client spritesheet VFX clip ID (<see cref="VfxClipId"/>, ADR-048), or <c>0</c> for generic attack VFX.</summary>
    [SerializeOrder(12)]
    public VfxClipId VisualVfxId { get; set; }
}

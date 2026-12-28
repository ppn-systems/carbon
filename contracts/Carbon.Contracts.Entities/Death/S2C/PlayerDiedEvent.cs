// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Entities.Death.C2S;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Entities.Death.S2C;

/// <summary>
/// Server push to a player who just died (ADR-031). The player stays dead until they send a
/// <see cref="RespawnCharacter"/>. Ids only: the client localizes the killer and the text.
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class PlayerDiedEvent : PacketBase<PlayerDiedEvent>, IPacketStaticOpcode
{
    /// <inheritdoc/>
    public static ushort StaticOpCode => EntityOpCode.PlayerDiedEvent;

    /// <summary>What killed the player.</summary>
    [SerializeOrder(0)]
    public DeathCause Cause { get; set; }

    /// <summary>The killer's monster archetype id when <see cref="Cause"/> is <see cref="DeathCause.Monster"/>, otherwise 0.</summary>
    [SerializeOrder(1)]
    public ushort KillerArchetypeId { get; set; }

    /// <summary>Gold debited and left on the ground where the player died (ADR-122 D1); 0 when nothing dropped.</summary>
    [SerializeOrder(2)]
    public long GoldDropped { get; set; }

    /// <summary>How long the dropped gold stays on the ground, in seconds; 0 when nothing dropped.</summary>
    [SerializeOrder(3)]
    public ushort LootLifetimeSeconds { get; set; }

    /// <summary>
    /// Diamonds a revival where the player fell costs (<see cref="RespawnCharacter"/> with
    /// <see cref="RespawnMode.InPlaceWithDiamond"/>); 0 when it is free.
    /// </summary>
    [SerializeOrder(4)]
    public int ReviveDiamonds { get; set; }

    /// <summary>
    /// The day of the world the player's one life ended on (ADR-202): no respawn, only looking on. 0 when it can rise again.
    /// </summary>
    [SerializeOrder(5)]
    public int EndedOnDay { get; set; }
}

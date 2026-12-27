// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;
using Nalix.Codec.Serialization;

namespace Carbon.Contracts.Entities.Vitals.S2C;

/// <summary>
/// The local player's active status effects (ADR-029 D9). Sent to the owning connection only, at
/// world entry and whenever an effect is added, stacked, refreshed, replaced or removed; the client counts the remaining
/// time down locally between syncs. Carries ids and numbers only; names and descriptions are client-localized.
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class StatusEffectsChangedEvent : PacketBase<StatusEffectsChangedEvent>, IPacketStaticOpcode
{
    static StatusEffectsChangedEvent() => FormatterProvider.RegisterAllFormatters<StatusEffectWire>();

    /// <inheritdoc/>
    public static ushort StaticOpCode => EntityOpCode.StatusEffectsChangedEvent;

    /// <summary>The active effects.</summary>
    [SerializeOrder(0)]
    public ReadOnlyMemory<StatusEffectWire> Effects { get; set; }
}

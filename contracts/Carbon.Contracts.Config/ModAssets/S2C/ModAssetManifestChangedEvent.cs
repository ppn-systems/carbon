// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Config.Documents;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Config.ModAssets.S2C;

/// <summary>
/// Server-authoritative inventory of active server mods and their syncable client asset files (<c>assets/*</c>),
/// sent before world entry and pushed again on server hot-reload (ADR-071).
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class ModAssetManifestChangedEvent : PacketBase<ModAssetManifestChangedEvent>, IPacketStaticOpcode
{
    /// <inheritdoc/>
    public static ushort StaticOpCode => ConfigOpCode.ModAssetManifestChangedEvent;

    /// <summary>Monotonic server asset manifest version; increments whenever active mods or asset hashes change.</summary>
    [SerializeOrder(0)]
    public uint ManifestVersion { get; set; }

    /// <summary>Active server mods, in load order (<see cref="ConfigProtocolLimits.MaxServerMods"/> cap).</summary>
    [SerializeOrder(1)]
    public ModWire[] Mods { get; set; } = [];

    /// <summary>Their client asset files.</summary>
    [SerializeOrder(2)]
    public ModAssetFileWire[] Files { get; set; } = [];
}

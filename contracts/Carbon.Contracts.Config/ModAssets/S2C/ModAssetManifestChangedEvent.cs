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

    /// <summary>Ordered IDs of active server mods (<see cref="ConfigProtocolLimits.MaxServerMods"/> cap).</summary>
    [SerializeOrder(1)]
    public string[] ModIds { get; set; } = [];

    /// <summary>Display names parallel to <see cref="ModIds"/>.</summary>
    [SerializeOrder(2)]
    public string[] ModNames { get; set; } = [];

    /// <summary>Version strings parallel to <see cref="ModIds"/>.</summary>
    [SerializeOrder(3)]
    public string[] ModVersions { get; set; } = [];

    /// <summary>Canonical mod asset wire paths (<c>&lt;modId&gt;/&lt;category&gt;/&lt;relPath&gt;</c>).</summary>
    [SerializeOrder(4)]
    public string[] Paths { get; set; } = [];

    /// <summary>64-bit FNV-1a hashes parallel to <see cref="Paths"/>.</summary>
    [SerializeOrder(5)]
    public ulong[] ContentHashes { get; set; } = [];

    /// <summary>Exact file byte lengths parallel to <see cref="Paths"/>.</summary>
    [SerializeOrder(6)]
    public int[] ByteLengths { get; set; } = [];
}

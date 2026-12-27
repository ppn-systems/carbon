// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Config.ModAssets.S2C;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Config.ModAssets.C2S;

/// <summary>
/// Sent by the client after a <see cref="ModAssetManifestChangedEvent"/> for every asset path whose content hash is
/// absent from its local blob cache. The server responds with a stream of <see cref="FetchModAssetsReply"/> packets
/// ending in a terminator (ADR-071).
/// </summary>
[Packet]
[PacketIdempotent]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class FetchModAssets : PacketBase<FetchModAssets>, IPacketStaticOpcode
{
    /// <inheritdoc/>
    public static ushort StaticOpCode => ConfigOpCode.FetchModAssets;

    /// <summary>Manifest version the client is syncing against.</summary>
    [SerializeOrder(0)]
    public uint ManifestVersion { get; set; }

    /// <summary>Canonical paths requested from <see cref="ModAssetManifestChangedEvent.Files"/>.</summary>
    [SerializeOrder(1)]
    public string[] Paths { get; set; } = [];
}

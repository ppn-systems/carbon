// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Diagnostics.CodeAnalysis;
using Carbon.Contracts.Common.Wire;
using Carbon.Contracts.Config.Documents;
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
public sealed partial class FetchModAssets : PacketBase<FetchModAssets>, IPacketStaticOpcode, IPacketValidatable
{
    /// <summary>Most assets one request names.</summary>
    public const int MaxPaths = ConfigProtocolLimits.MaxModAssets;

    /// <summary>Longest asset path.</summary>
    public const int MaxPathsItemLength = ConfigProtocolLimits.MaxAssetPathLength;

    /// <inheritdoc/>
    public static ushort StaticOpCode => ConfigOpCode.FetchModAssets;

    /// <summary>Manifest version the client is syncing against.</summary>
    [SerializeOrder(0)]
    public uint ManifestVersion { get; set; }

    /// <summary>Canonical paths requested from <see cref="ModAssetManifestChangedEvent.Paths"/>.</summary>
    [SerializeOrder(1)]
    public string[] Paths { get; set; } = [];

    /// <inheritdoc/>
    public bool Validate([NotNullWhen(false)] out string? failureReason)
    {
        bool fits = WireBounds.Ids(this.Paths, MaxPaths, MaxPathsItemLength);
        failureReason = fits ? null : "FetchModAssets is out of its bounds.";
        return fits;
    }
}

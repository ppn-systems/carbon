// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Config.Documents.S2C;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Config.Documents.C2S;

/// <summary>
/// Sent by the client after a <see cref="ConfigManifest"/> for every document that is missing from its
/// cache or whose cached hash differs. The server answers with a stream of <see cref="ConfigDocument"/>
/// chunks ending in a terminator.
/// </summary>
[Packet]
[PacketIdempotent]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class ConfigRequest : PacketBase<ConfigRequest>, IPacketStaticOpcode
{
    /// <inheritdoc/>
    public static ushort StaticOpCode => ConfigOpCode.Request;

    /// <summary>Manifest version the client is syncing against.</summary>
    [SerializeOrder(0)]
    public uint ManifestVersion { get; set; }

    /// <summary>Names of the requested documents (at most <see cref="ConfigProtocolLimits.MaxDocuments"/>).</summary>
    [SerializeOrder(1)]
    public string[] Names { get; set; } = [];
}

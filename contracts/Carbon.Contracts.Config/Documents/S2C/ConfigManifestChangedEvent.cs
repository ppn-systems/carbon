// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Config.Documents.C2S;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Config.Documents.S2C;

/// <summary>
/// Server-authoritative list of every config document, sent before world entry and pushed again whenever
/// a hot reload changes a document. /// The client requests (<see cref="FetchConfigDocuments"/>) every document whose cached hash differs.
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class ConfigManifestChangedEvent : PacketBase<ConfigManifestChangedEvent>, IPacketStaticOpcode
{
    /// <inheritdoc/>
    public static ushort StaticOpCode => ConfigOpCode.ConfigManifestChangedEvent;

    /// <summary>Monotonic manifest version; increases on every reload that changes a document.</summary>
    [SerializeOrder(0)]
    public uint ManifestVersion { get; set; }

    /// <summary>Every document.</summary>
    [SerializeOrder(1)]
    public ConfigDocumentWire[] Documents { get; set; } = [];
}

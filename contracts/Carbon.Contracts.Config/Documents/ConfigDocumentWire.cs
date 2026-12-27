// Copyright (c) 2026 PPN Systems. All rights reserved.

using Nalix.Abstractions.Serialization;

namespace Carbon.Contracts.Config.Documents;

/// <summary>One config document of the manifest.</summary>
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public partial record struct ConfigDocumentWire
{
    /// <summary>Document name (see <see cref="ConfigDocumentName"/>).</summary>
    [SerializeOrder(0)]
    public string Name { get; set; }

    /// <summary>64-bit FNV-1a hash of the document's canonical UTF-8 bytes.</summary>
    [SerializeOrder(1)]
    public ulong ContentHash { get; set; }

    /// <summary>Canonical byte length.</summary>
    [SerializeOrder(2)]
    public int ByteLength { get; set; }

    /// <summary>Increases each time the document's hash changes.</summary>
    [SerializeOrder(3)]
    public uint Version { get; set; }
}

// Copyright (c) 2026 PPN Systems. All rights reserved.

using Nalix.Abstractions.Serialization;

namespace Carbon.Contracts.Config.ModAssets;

/// <summary>One syncable client asset file of a mod.</summary>
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public partial record struct ModAssetFileWire
{
    /// <summary>Canonical wire path (<c>&lt;modId&gt;/&lt;category&gt;/&lt;relPath&gt;</c>).</summary>
    [SerializeOrder(0)]
    public string Path { get; set; }

    /// <summary>64-bit FNV-1a hash of the file.</summary>
    [SerializeOrder(1)]
    public ulong ContentHash { get; set; }

    /// <summary>Exact byte length.</summary>
    [SerializeOrder(2)]
    public int ByteLength { get; set; }
}

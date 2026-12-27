// Copyright (c) 2026 PPN Systems. All rights reserved.

using Nalix.Abstractions.Serialization;

namespace Carbon.Contracts.Config.ModAssets;

/// <summary>One active server mod.</summary>
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public partial record struct ModWire
{
    /// <summary>Mod id.</summary>
    [SerializeOrder(0)]
    public string Id { get; set; }

    /// <summary>Display name.</summary>
    [SerializeOrder(1)]
    public string Name { get; set; }

    /// <summary>Version string.</summary>
    [SerializeOrder(2)]
    public string Version { get; set; }
}

// Copyright (c) 2026 PPN Systems. All rights reserved.

using Nalix.Abstractions.Serialization;

namespace Carbon.Contracts.Social.GuildVault;

/// <summary>One line of the vault log (ADR-085 D6).</summary>
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public partial record struct GuildVaultLogLineWire
{
    /// <summary>Who did it.</summary>
    [SerializeOrder(0)]
    public string Name { get; set; }

    /// <summary>What they did.</summary>
    [SerializeOrder(1)]
    public GuildVaultLogKind Kind { get; set; }

    /// <summary>The item; 0 for a donation.</summary>
    [SerializeOrder(2)]
    public ushort ItemId { get; set; }

    /// <summary>Units moved, or gold donated.</summary>
    [SerializeOrder(3)]
    public long Amount { get; set; }

    /// <summary>When it happened.</summary>
    [SerializeOrder(4)]
    public long AtUnixMs { get; set; }
}

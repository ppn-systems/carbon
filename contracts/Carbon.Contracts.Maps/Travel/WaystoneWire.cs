// Copyright (c) 2026 PPN Systems. All rights reserved.

using Nalix.Abstractions.Serialization;

namespace Carbon.Contracts.Maps.Travel;

/// <summary>One place a traveller can go (ADR-126 D6).</summary>
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public partial record struct WaystoneWire
{
    /// <summary>Destination id.</summary>
    [SerializeOrder(0)]
    public ulong Id { get; set; }

    /// <summary>Player-given name; empty when none.</summary>
    [SerializeOrder(1)]
    public string Name { get; set; }

    /// <summary>What the destination is.</summary>
    [SerializeOrder(2)]
    public WaystoneDestinationKind Kind { get; set; }

    /// <summary>World of the destination.</summary>
    [SerializeOrder(3)]
    public string WorldId { get; set; }

    /// <summary>Destination tile X.</summary>
    [SerializeOrder(4)]
    public int TileX { get; set; }

    /// <summary>Destination tile Y.</summary>
    [SerializeOrder(5)]
    public int TileY { get; set; }

    /// <summary><c>BiomeKind</c> of the destination tile.</summary>
    [SerializeOrder(6)]
    public byte Biome { get; set; }
}

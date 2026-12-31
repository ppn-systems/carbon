// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.VectorArt.Biomes;

/// <summary>
/// Pre-compiled biome visual configuration and surface micro-detail decals loaded from <c>biomes/*.cvg.json</c>.
/// </summary>
public sealed class CompiledBiomeArt
{
    /// <summary>Initializes a compiled biome blueprint.</summary>
    public CompiledBiomeArt(byte biomeId, string id, string displayName, BiomeGroundLook ground, BiomeCliffColors cliff, BiomeTileDetails details)
    {
        this.BiomeId = biomeId;
        this.Id = id;
        this.DisplayName = displayName;
        this.Ground = ground;
        this.Cliff = cliff;
        this.Details = details;
    }

    /// <summary>Numeric biome ID matching <c>BiomeKind</c>.</summary>
    public byte BiomeId { get; }

    /// <summary>Canonical biome identifier.</summary>
    public string Id { get; }

    /// <summary>Human-readable biome display name.</summary>
    public string DisplayName { get; }

    /// <summary>Gets how the ground looks.</summary>
    public BiomeGroundLook Ground { get; }

    /// <summary>Gets the colours of the cliff walls.</summary>
    public BiomeCliffColors Cliff { get; }

    /// <summary>Gets the micro-details of the tiles.</summary>
    public BiomeTileDetails Details { get; }
}

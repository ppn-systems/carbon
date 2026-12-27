// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Text.Json.Nodes;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Animation;
using Carbon.Desktop.VectorArt.Biomes;

namespace Carbon.ArtStudio.Catalog;

/// <summary>Holds the compiled runtime object and metadata for a single <c>.cvg.json</c> target.</summary>
internal sealed record CompiledTarget(
    string SourcePath,
    string Id,
    string DisplayName,
    ArtCategory Category,
    JsonObject RawJson,
    VectorArtLibrary Library,
    VectorArtLibrary SilhouetteLibrary,
    CompiledItemVectorArt? Item,
    CompiledVectorRig? Rig,
    CompiledRideArt? Ride,
    CompiledPropArt? Prop,
    CompiledStructureArt? Structure,
    CompiledBiomeArt? Biome);

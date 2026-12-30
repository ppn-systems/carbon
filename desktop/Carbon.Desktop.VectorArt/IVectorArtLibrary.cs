// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using Carbon.Desktop.VectorArt.Animation.Compiled;
using Carbon.Desktop.VectorArt.Biomes;
using Carbon.Desktop.VectorArt.Compiled;

namespace Carbon.Desktop.VectorArt;

/// <summary>
/// Dependency-inverted store port supplying declarative <c>.cvg.json</c> vector rigs and item artwork (DIP/OCP).
/// </summary>
public interface IVectorArtLibrary
{
    /// <summary>Gets the first playable character rig of the catalog, drawn when a look names no loaded rig.</summary>
    CompiledVectorRig? DefaultCharacterRig { get; }

    /// <summary>
    /// Resolves a playable character rig by its art-relative file, as <c>races.json</c> names it per body type (ADR-042).
    /// </summary>
    /// <param name="rigFile">Rig file relative to the art root (e.g. <c>characters/base_hero.cvg.json</c>).</param>
    /// <param name="rig">The compiled rig.</param>
    /// <returns><see langword="true"/> when the catalog declares that file under <c>characters</c>.</returns>
    bool TryGetCharacterRig(string rigFile, [NotNullWhen(true)] out CompiledVectorRig? rig);

    /// <summary>Resolves a monster rig by archetype ID (<c>101..107</c>).</summary>
    bool TryGetMonster(ushort archetypeId, [NotNullWhen(true)] out CompiledVectorRig? rig);

    /// <summary>Resolves an NPC rig by archetype ID (<c>201..204</c>).</summary>
    bool TryGetNpc(ushort archetypeId, [NotNullWhen(true)] out CompiledVectorRig? rig);

    /// <summary>Resolves an inventory item vector definition by item ID (<c>1..32</c>).</summary>
    bool TryGetItem(uint itemId, [NotNullWhen(true)] out CompiledItemVectorArt? item);

    /// <summary>
    /// Resolves the animal or boat an item calls, as <c>mounts/catalog.cvg.json</c> or <c>boats/catalog.cvg.json</c>
    /// declares it.
    /// </summary>
    /// <param name="itemId">The item.</param>
    /// <param name="ride">The compiled art.</param>
    /// <returns><see langword="true"/> when a catalogue lists the item.</returns>
    bool TryGetRide(uint itemId, [NotNullWhen(true)] out CompiledRideArt? ride);

    /// <summary>Resolves a HUD icon (e.g. <c>coin</c>, <c>diamond</c>) declared under <c>uiIcons</c> in <c>catalog.cvg.json</c>.</summary>
    bool TryGetUiIcon(string iconId, [NotNullWhen(true)] out CompiledItemVectorArt? icon);

    /// <summary>
    /// Resolves the sapling every tree shows at the sapling growth stage (ADR-040), declared as <c>treeSapling</c> in
    /// <c>catalog.cvg.json</c>.
    /// </summary>
    /// <param name="sapling">The compiled art.</param>
    /// <returns><see langword="true"/> when the catalog declares it.</returns>
    bool TryGetTreeSapling([NotNullWhen(true)] out CompiledPropArt? sapling);

    /// <summary>Resolves a compiled natural prop/tree definition by <c>MapPropKind</c> (<c>1..22</c>).</summary>
    bool TryGetProp(byte propType, [NotNullWhen(true)] out CompiledPropArt? prop);

    /// <summary>Resolves a compiled biome visual blueprint by <c>BiomeKind</c> (<c>0..13</c>).</summary>
    bool TryGetBiome(byte biomeId, [NotNullWhen(true)] out CompiledBiomeArt? biome);

    /// <summary>Resolves a compiled structure blueprint by <c>StructureKind</c> (<c>1..8</c>).</summary>
    bool TryGetStructure(byte structureType, [NotNullWhen(true)] out CompiledStructureArt? structureArt);

    /// <summary>Gets the things households keep on their front walls and flat roofs.</summary>
    IReadOnlyList<CompiledHouseArt> HouseThings { get; }
}

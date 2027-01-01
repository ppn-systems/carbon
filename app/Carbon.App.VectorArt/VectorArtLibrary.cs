// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.App.Abstractions.Configuration;
using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using Carbon.App.VectorArt.Biomes;
using Carbon.App.VectorArt.Compilation;
using Carbon.App.VectorArt.Compiled;
using Carbon.App.VectorArt.Compiled.Rigs;

namespace Carbon.App.VectorArt;

/// <summary>
/// File-backed <see cref="IVectorArtLibrary"/> serving compiled <c>.cvg.json</c> blueprints with zero-allocation
/// <c>O(1)</c> lookups and layered community mod art overlay support (ADR-069).
/// </summary>
public sealed class VectorArtLibrary : IVectorArtLibrary
{
    private const ushort DefaultMonsterFallbackId = 101;
    private const ushort DefaultNpcFallbackId = 201;

    private readonly Dictionary<string, CompiledVectorRig> _characterRigs = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, CompiledItemVectorArt> _uiIcons = new(StringComparer.Ordinal);
    private readonly DenseArtTable<CompiledVectorRig> _monsters = new(256);
    private readonly DenseArtTable<CompiledVectorRig> _npcs = new(256);
    private readonly DenseArtTable<CompiledItemVectorArt> _items = new(64);
    private readonly Dictionary<uint, CompiledRideArt> _rides = new(8);
    private readonly DenseArtTable<CompiledPropArt> _props = new(32);
    private readonly DenseArtTable<CompiledBiomeArt> _biomes = new(32);
    private readonly DenseArtTable<CompiledStructureArt> _structures = new(16);

    private readonly List<CompiledHouseArt> _houseThings = new(16);

    private CompiledVectorRig? _defaultCharacterRig;
    private CompiledPropArt? _treeSapling;

    internal VectorArtLibrary()
    {
    }

    /// <summary>Gets the builds the rigs of the catalog and of mods move as.</summary>
    internal BuildShelf Builds { get; } = new();

    /// <summary>Gets total loaded character body rigs.</summary>
    public int CharacterCount => _characterRigs.Count;

    /// <summary>Gets total loaded monster rigs.</summary>
    public int MonsterCount => _monsters.Count;

    /// <summary>Gets total loaded NPC rigs.</summary>
    public int NpcCount => _npcs.Count;

    /// <summary>Gets total loaded item vector definitions.</summary>
    public int ItemCount => _items.Count;

    /// <summary>Gets total loaded world prop/tree blueprints.</summary>
    public int PropCount => _props.Count;

    /// <summary>Gets total loaded biome visual blueprints.</summary>
    public int BiomeCount => _biomes.Count;

    /// <summary>Gets total loaded mounts and boats.</summary>
    public int RideCount => _rides.Count;

    /// <summary>Gets total loaded structure blueprints.</summary>
    public int StructureCount => _structures.Count;

    /// <summary>
    /// Attempts to load external <c>.cvg.json</c> assets from <paramref name="hintDirectory"/> or discovered
    /// <c>resources/art</c>, then applies any mod pack art overlays in load order (ADR-069).
    /// </summary>
    public static VectorArtLibrary? LoadOrDefault(string? hintDirectory = null, IReadOnlyList<string>? overlayDirectories = null) =>
        LoadOrDefault(ResourcePathLocator.Machine(), hintDirectory, overlayDirectories);

    /// <summary>The same, with the shipped art searched for in <paramref name="resources"/>.</summary>
    public static VectorArtLibrary? LoadOrDefault(
        ResourceRoots resources, string? hintDirectory = null, IReadOnlyList<string>? overlayDirectories = null)
    {
        string? root = VectorArtValidator.TryFindArtRootDirectory(resources, hintDirectory);
        return root is not null ? LoadFromDirectory(root, overlayDirectories) : null;
    }

    /// <summary>Loads and validates every blueprint declared in <c>catalog.cvg.json</c> under <paramref name="artRoot"/> and applies optional overlays.</summary>
    public static VectorArtLibrary LoadFromDirectory(string artRoot, IReadOnlyList<string>? overlayDirectories = null) =>
        VectorArtCatalogLoader.LoadFromDirectory(artRoot, overlayDirectories);

    internal void SetCharacterRig(string file, CompiledVectorRig compiled)
    {
        _characterRigs[NormalizeRigPath(file)] = compiled;
        _defaultCharacterRig ??= compiled;
    }

    internal void SetMonsterRig(ushort id, CompiledVectorRig compiled) => _monsters.Set(id, compiled);

    internal void SetNpcRig(ushort id, CompiledVectorRig compiled) => _npcs.Set(id, compiled);

    internal void SetItemArt(uint id, CompiledItemVectorArt compiled) => _items.Set(id, compiled);

    internal void SetRideArt(CompiledRideArt compiled) => _rides[compiled.ItemId] = compiled;

    internal void SetUiIcon(string id, CompiledItemVectorArt compiled) => _uiIcons[id] = compiled;

    internal void SetTreeSapling(CompiledPropArt compiled) => _treeSapling = compiled;

    internal void SetPropArt(byte id, CompiledPropArt compiled) => _props.Set(id, compiled);

    internal void SetBiomeArt(byte id, CompiledBiomeArt compiled) => _biomes.Set(id, compiled);

    // A pack's thing takes the place of the one with its id.
    internal void SetHouseThing(CompiledHouseArt compiled)
    {
        int at = _houseThings.FindIndex(thing => string.Equals(thing.Id, compiled.Id, StringComparison.Ordinal));
        if (at < 0)
        {
            _houseThings.Add(compiled);
        }
        else
        {
            _houseThings[at] = compiled;
        }
    }

    /// <inheritdoc/>
    public IReadOnlyList<CompiledHouseArt> HouseThings => _houseThings;

    internal void SetStructureArt(byte id, CompiledStructureArt compiled) => _structures.Set(id, compiled);

    /// <inheritdoc/>
    public CompiledVectorRig? DefaultCharacterRig => _defaultCharacterRig;

    /// <inheritdoc/>
    public bool TryGetCharacterRig(string rigFile, [NotNullWhen(true)] out CompiledVectorRig? rig)
    {
        ArgumentNullException.ThrowIfNull(rigFile);
        return _characterRigs.TryGetValue(NormalizeRigPath(rigFile), out rig);
    }

    /// <inheritdoc/>
    public bool TryGetMonster(ushort archetypeId, [NotNullWhen(true)] out CompiledVectorRig? rig) =>
        _monsters.TryGet(archetypeId, out rig) || _monsters.TryGet(DefaultMonsterFallbackId, out rig);

    /// <inheritdoc/>
    public bool TryGetNpc(ushort archetypeId, [NotNullWhen(true)] out CompiledVectorRig? rig) =>
        _npcs.TryGet(archetypeId, out rig) || _npcs.TryGet(DefaultNpcFallbackId, out rig);

    /// <inheritdoc/>
    public bool TryGetUiIcon(string iconId, [NotNullWhen(true)] out CompiledItemVectorArt? icon)
    {
        ArgumentNullException.ThrowIfNull(iconId);
        return _uiIcons.TryGetValue(iconId, out icon);
    }

    /// <inheritdoc/>
    public bool TryGetItem(uint itemId, [NotNullWhen(true)] out CompiledItemVectorArt? item) =>
        _items.TryGet(itemId, out item);

    /// <inheritdoc/>
    public bool TryGetRide(uint itemId, [NotNullWhen(true)] out CompiledRideArt? ride) =>
        _rides.TryGetValue(itemId, out ride);

    /// <inheritdoc/>
    public bool TryGetTreeSapling([NotNullWhen(true)] out CompiledPropArt? sapling)
    {
        sapling = _treeSapling;
        return sapling is not null;
    }

    /// <inheritdoc/>
    public bool TryGetProp(byte propType, [NotNullWhen(true)] out CompiledPropArt? prop) =>
        _props.TryGet(propType, out prop);

    /// <inheritdoc/>
    public bool TryGetBiome(byte biomeId, [NotNullWhen(true)] out CompiledBiomeArt? biome) =>
        _biomes.TryGet(biomeId, out biome);

    /// <inheritdoc/>
    public bool TryGetStructure(byte structureType, [NotNullWhen(true)] out CompiledStructureArt? structureArt) =>
        _structures.TryGet(structureType, out structureArt);

    // Every frame looks up a rig by its path, so the characters to trim are not built per call.
    private static readonly char[] s_rigPathPrefix = ['.', '/'];

    private static string NormalizeRigPath(string file) => file.Replace('\\', '/').TrimStart(s_rigPathPrefix);
}

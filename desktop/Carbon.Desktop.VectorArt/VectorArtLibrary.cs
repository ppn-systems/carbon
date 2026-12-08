// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Text.Json;
using Carbon.Desktop.VectorArt.Animation;
using Carbon.Desktop.VectorArt.Biomes;
using Carbon.Desktop.VectorArt.Dtos;
using Carbon.Maps.Biomes;

namespace Carbon.Desktop.VectorArt;

/// <summary>
/// File-backed <see cref="IVectorArtStore"/> implementation compiling external <c>.cvg.json</c> blueprints
/// into direct <c>O(1)</c> flat lookup tables using Native-AOT JSON serialization with zero raster image dependencies.
/// </summary>
public sealed class VectorArtLibrary : IVectorArtStore
{
    private readonly Dictionary<string, CompiledVectorRig> _characterRigs = new(StringComparer.OrdinalIgnoreCase);
    private CompiledVectorRig? _defaultCharacterRig;
    private CompiledVectorRig?[] _monsterTable = [];
    private CompiledVectorRig?[] _npcTable = [];
    private CompiledItemVectorArt?[] _itemTable = [];
    private readonly Dictionary<string, CompiledItemVectorArt> _uiIcons = new(StringComparer.Ordinal);
    private CompiledPropArt?[] _propTable = [];
    private CompiledBiomeArt?[] _biomeTable = [];
    private CompiledStructureArt?[] _structureTable = [];
    private readonly Dictionary<ushort, CompiledVectorRig> _overflowMonsters = new();
    private readonly Dictionary<ushort, CompiledVectorRig> _overflowNpcs = new();
    private readonly Dictionary<uint, CompiledItemVectorArt> _overflowItems = new();
    private readonly Dictionary<byte, CompiledPropArt> _overflowProps = new();
    private readonly Dictionary<byte, CompiledBiomeArt> _overflowBiomes = new();
    private readonly Dictionary<byte, CompiledStructureArt> _overflowStructures = new();

    private int _monsterCount;
    private int _npcCount;
    private int _itemCount;
    private int _propCount;
    private CompiledPropArt? _treeSapling;
    private int _biomeCount;
    private int _structureCount;

    private VectorArtLibrary()
    {
    }

    /// <summary>Gets total loaded character body rigs.</summary>
    public int CharacterCount => _characterRigs.Count;

    /// <summary>Gets total loaded monster rigs.</summary>
    public int MonsterCount => _monsterCount;

    /// <summary>Gets total loaded NPC rigs.</summary>
    public int NpcCount => _npcCount;

    /// <summary>Gets total loaded item vector definitions.</summary>
    public int ItemCount => _itemCount;

    /// <summary>Gets total loaded world prop/tree blueprints.</summary>
    public int PropCount => _propCount;

    /// <summary>Gets total loaded biome visual blueprints.</summary>
    public int BiomeCount => _biomeCount;

    /// <summary>Gets total loaded structure blueprints.</summary>
    public int StructureCount => _structureCount;

    /// <summary>
    /// Attempts to load external <c>.cvg.json</c> assets from <paramref name="hintDirectory"/> or discovered <c>resources/art</c>,
    /// then applies any mod pack art overlays in load order (ADR-069).
    /// </summary>
    public static VectorArtLibrary? LoadOrDefault(string? hintDirectory = null, IReadOnlyList<string>? overlayDirectories = null)
    {
        string? root = VectorArtValidator.TryFindArtRootDirectory(hintDirectory);
        return root is not null ? LoadFromDirectory(root, overlayDirectories) : null;
    }

    /// <summary>Loads and validates every blueprint declared in <c>catalog.cvg.json</c> under <paramref name="artRoot"/> and applies optional overlays.</summary>
    public static VectorArtLibrary LoadFromDirectory(string artRoot, IReadOnlyList<string>? overlayDirectories = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(artRoot);

        string catalogPath = Path.Combine(artRoot, "catalog.cvg.json");
        if (!File.Exists(catalogPath))
        {
            throw new FileNotFoundException($"Vector catalog not found: {catalogPath}", catalogPath);
        }

        CvgCatalogDto catalog = JsonSerializer.Deserialize(
            File.ReadAllText(catalogPath),
            CvgJsonContext.Default.CvgCatalogDto)
            ?? throw new InvalidDataException("catalog.cvg.json deserialized to null.");

        VectorArtLibrary lib = new();
        Dictionary<string, CompiledVectorRig> compiledCache = new(StringComparer.OrdinalIgnoreCase);

        for (int i = 0; i < catalog.Characters.Count; i++)
        {
            CvgCharacterCatalogDto entry = catalog.Characters[i];
            string fullPath = Path.GetFullPath(Path.Combine(artRoot, entry.File));
            if (!compiledCache.TryGetValue(fullPath, out CompiledVectorRig? compiled))
            {
                compiled = CvgBlueprintCompiler.CompileRig(
                    fullPath,
                    entry.Title,
                    "ADVENTURER",
                    1,
                    entry.AccentColor);
                compiledCache[fullPath] = compiled;
            }

            // Keyed by the art-relative file races.json names per body type (ADR-042).
            lib._characterRigs[NormalizeRigPath(entry.File)] = compiled;
            lib._defaultCharacterRig ??= compiled;
        }

        (lib._monsterTable, lib._monsterCount) = BuildTable(
            catalog.Monsters,
            101,
            static e => e.ArchetypeId,
            e => CvgBlueprintCompiler.CompileRig(
                Path.Combine(artRoot, e.File),
                e.Title,
                e.Subtitle,
                e.Level,
                e.AccentColor,
                e.Elite));

        (lib._npcTable, lib._npcCount) = BuildTable(
            catalog.Npcs,
            201,
            static e => e.ArchetypeId,
            e => CvgBlueprintCompiler.CompileRig(
                Path.Combine(artRoot, e.File),
                e.Title,
                e.Subtitle,
                1,
                e.AccentColor));

        (lib._itemTable, lib._itemCount) = BuildTable(
            catalog.Items,
            32,
            static e => checked((int)e.ItemId),
            e => CvgBlueprintCompiler.CompileItem(Path.Combine(artRoot, e.File)));

        for (int i = 0; i < catalog.UiIcons.Count; i++)
        {
            CvgUiIconCatalogDto entry = catalog.UiIcons[i];
            lib._uiIcons[entry.Id] = CvgBlueprintCompiler.CompileItem(Path.Combine(artRoot, entry.File));
        }

        if (catalog.TreeSapling is { File.Length: > 0 } sapling)
        {
            lib._treeSapling = CvgBlueprintCompiler.CompileProp(Path.Combine(artRoot, sapling.File));
        }

        (lib._propTable, lib._propCount) = BuildTable(
            catalog.Props,
            22,
            static e => e.PropType,
            e => CvgBlueprintCompiler.CompileProp(Path.Combine(artRoot, e.File)));

        (lib._biomeTable, lib._biomeCount) = BuildTable(
            catalog.Biomes,
            13,
            static e => e.BiomeId,
            e => CvgBlueprintCompiler.CompileBiome(Path.Combine(artRoot, e.File)));

        (lib._structureTable, lib._structureCount) = BuildTable(
            catalog.Structures,
            8,
            static e => e.StructureType,
            e => CvgBlueprintCompiler.CompileStructure(Path.Combine(artRoot, e.File)));

        if (overlayDirectories is not null)
        {
            for (int i = 0; i < overlayDirectories.Count; i++)
            {
                lib.ApplyOverlayDirectory(overlayDirectories[i]);
            }
        }

        return lib;
    }

    /// <summary>
    /// Compiles and merges any <c>.cvg.json</c> entries declared under <c>&lt;artDirectory&gt;/catalog.cvg.json</c> on top
    /// of this library (last-applied overlay wins per ID or rig path, ADR-069).
    /// </summary>
    public void ApplyOverlayDirectory(string artDirectory)
    {
        if (string.IsNullOrWhiteSpace(artDirectory))
        {
            return;
        }

        string catalogPath = Path.Combine(artDirectory, "catalog.cvg.json");
        if (!File.Exists(catalogPath))
        {
            return;
        }

        CvgCatalogDto? catalog = JsonSerializer.Deserialize(
            File.ReadAllText(catalogPath),
            CvgJsonContext.Default.CvgCatalogDto);
        if (catalog is null)
        {
            return;
        }

        Dictionary<string, CompiledVectorRig> compiledCache = new(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < catalog.Characters.Count; i++)
        {
            CvgCharacterCatalogDto entry = catalog.Characters[i];
            string fullPath = Path.GetFullPath(Path.Combine(artDirectory, entry.File));
            if (!compiledCache.TryGetValue(fullPath, out CompiledVectorRig? compiled))
            {
                compiled = CvgBlueprintCompiler.CompileRig(fullPath, entry.Title, "ADVENTURER", 1, entry.AccentColor);
                compiledCache[fullPath] = compiled;
            }

            _characterRigs[NormalizeRigPath(entry.File)] = compiled;
            _defaultCharacterRig ??= compiled;
        }

        for (int i = 0; i < catalog.Monsters.Count; i++)
        {
            CvgArchetypeCatalogDto entry = catalog.Monsters[i];
            CompiledVectorRig compiled = CvgBlueprintCompiler.CompileRig(
                Path.Combine(artDirectory, entry.File),
                entry.Title,
                entry.Subtitle,
                entry.Level,
                entry.AccentColor,
                entry.Elite);
            this.SetMonsterRig(entry.ArchetypeId, compiled);
        }

        for (int i = 0; i < catalog.Npcs.Count; i++)
        {
            CvgArchetypeCatalogDto entry = catalog.Npcs[i];
            CompiledVectorRig compiled = CvgBlueprintCompiler.CompileRig(
                Path.Combine(artDirectory, entry.File),
                entry.Title,
                entry.Subtitle,
                1,
                entry.AccentColor);
            this.SetNpcRig(entry.ArchetypeId, compiled);
        }

        for (int i = 0; i < catalog.Items.Count; i++)
        {
            CvgItemCatalogDto entry = catalog.Items[i];
            CompiledItemVectorArt compiled = CvgBlueprintCompiler.CompileItem(Path.Combine(artDirectory, entry.File));
            this.SetItemArt(entry.ItemId, compiled);
        }

        for (int i = 0; i < catalog.UiIcons.Count; i++)
        {
            CvgUiIconCatalogDto entry = catalog.UiIcons[i];
            _uiIcons[entry.Id] = CvgBlueprintCompiler.CompileItem(Path.Combine(artDirectory, entry.File));
        }

        if (catalog.TreeSapling is { File.Length: > 0 } sapling)
        {
            _treeSapling = CvgBlueprintCompiler.CompileProp(Path.Combine(artDirectory, sapling.File));
        }

        for (int i = 0; i < catalog.Props.Count; i++)
        {
            CvgPropCatalogDto entry = catalog.Props[i];
            CompiledPropArt compiled = CvgBlueprintCompiler.CompileProp(Path.Combine(artDirectory, entry.File));
            this.SetPropArt(entry.PropType, compiled);
        }

        for (int i = 0; i < catalog.Biomes.Count; i++)
        {
            CvgBiomeCatalogDto entry = catalog.Biomes[i];
            CompiledBiomeArt compiled = CvgBlueprintCompiler.CompileBiome(Path.Combine(artDirectory, entry.File));
            this.SetBiomeArt(entry.BiomeId, compiled);
        }

        for (int i = 0; i < catalog.Structures.Count; i++)
        {
            CvgStructureCatalogDto entry = catalog.Structures[i];
            CompiledStructureArt compiled = CvgBlueprintCompiler.CompileStructure(Path.Combine(artDirectory, entry.File));
            this.SetStructureArt(entry.StructureType, compiled);
        }
    }

    private void SetMonsterRig(ushort id, CompiledVectorRig compiled)
    {
        if (id < _monsterTable.Length)
        {
            if (_monsterTable[id] is null)
            {
                _monsterCount++;
            }

            _monsterTable[id] = compiled;
            return;
        }

        if (!_overflowMonsters.ContainsKey(id))
        {
            _monsterCount++;
        }

        _overflowMonsters[id] = compiled;
    }

    private void SetNpcRig(ushort id, CompiledVectorRig compiled)
    {
        if (id < _npcTable.Length)
        {
            if (_npcTable[id] is null)
            {
                _npcCount++;
            }

            _npcTable[id] = compiled;
            return;
        }

        if (!_overflowNpcs.ContainsKey(id))
        {
            _npcCount++;
        }

        _overflowNpcs[id] = compiled;
    }

    private void SetItemArt(uint id, CompiledItemVectorArt compiled)
    {
        if (id < (uint)_itemTable.Length)
        {
            if (_itemTable[id] is null)
            {
                _itemCount++;
            }

            _itemTable[id] = compiled;
            return;
        }

        if (!_overflowItems.ContainsKey(id))
        {
            _itemCount++;
        }

        _overflowItems[id] = compiled;
    }

    private void SetPropArt(byte id, CompiledPropArt compiled)
    {
        if (id < _propTable.Length)
        {
            if (_propTable[id] is null)
            {
                _propCount++;
            }

            _propTable[id] = compiled;
            return;
        }

        if (!_overflowProps.ContainsKey(id))
        {
            _propCount++;
        }

        _overflowProps[id] = compiled;
    }

    private void SetBiomeArt(byte id, CompiledBiomeArt compiled)
    {
        if (id < _biomeTable.Length)
        {
            if (_biomeTable[id] is null)
            {
                _biomeCount++;
            }

            _biomeTable[id] = compiled;
            return;
        }

        if (!_overflowBiomes.ContainsKey(id))
        {
            _biomeCount++;
        }

        _overflowBiomes[id] = compiled;
    }

    private void SetStructureArt(byte id, CompiledStructureArt compiled)
    {
        if (id < _structureTable.Length)
        {
            if (_structureTable[id] is null)
            {
                _structureCount++;
            }

            _structureTable[id] = compiled;
            return;
        }

        if (!_overflowStructures.ContainsKey(id))
        {
            _structureCount++;
        }

        _overflowStructures[id] = compiled;
    }

    private static (TCompiled?[] Table, int Count) BuildTable<TDto, TCompiled>(
        IReadOnlyList<TDto> entries,
        int minMaxId,
        Func<TDto, int> idSelector,
        Func<TDto, TCompiled> compiler)
        where TCompiled : class
    {
        int maxId = minMaxId;
        for (int i = 0; i < entries.Count; i++)
        {
            int id = idSelector(entries[i]);
            if (id > maxId)
            {
                maxId = id;
            }
        }

        TCompiled?[] table = new TCompiled?[maxId + 1];
        int count = 0;
        for (int i = 0; i < entries.Count; i++)
        {
            TDto entry = entries[i];
            int id = idSelector(entry);
            if (table[id] is null)
            {
                count++;
            }

            table[id] = compiler(entry);
        }

        return (table, count);
    }

    /// <inheritdoc/>
    public CompiledVectorRig? DefaultCharacterRig => _defaultCharacterRig;

    /// <inheritdoc/>
    public bool TryGetCharacterRig(string rigFile, [NotNullWhen(true)] out CompiledVectorRig? rig)
    {
        ArgumentNullException.ThrowIfNull(rigFile);
        return _characterRigs.TryGetValue(NormalizeRigPath(rigFile), out rig);
    }

    private static string NormalizeRigPath(string file) => file.Replace('\\', '/').TrimStart('.', '/');

    /// <inheritdoc/>
    public bool TryGetMonster(ushort archetypeId, [NotNullWhen(true)] out CompiledVectorRig? rig)
    {
        if (archetypeId < _monsterTable.Length && _monsterTable[archetypeId] is { } found)
        {
            rig = found;
            return true;
        }

        if (_overflowMonsters.TryGetValue(archetypeId, out rig))
        {
            return true;
        }

        if (_monsterTable.Length > 101 && _monsterTable[101] is { } fallback)
        {
            rig = fallback;
            return true;
        }

        rig = null;
        return false;
    }

    /// <inheritdoc/>
    public bool TryGetNpc(ushort archetypeId, [NotNullWhen(true)] out CompiledVectorRig? rig)
    {
        if (archetypeId < _npcTable.Length && _npcTable[archetypeId] is { } found)
        {
            rig = found;
            return true;
        }

        if (_overflowNpcs.TryGetValue(archetypeId, out rig))
        {
            return true;
        }

        if (_npcTable.Length > 201 && _npcTable[201] is { } fallback)
        {
            rig = fallback;
            return true;
        }

        rig = null;
        return false;
    }

    /// <inheritdoc/>
    public bool TryGetUiIcon(string iconId, [NotNullWhen(true)] out CompiledItemVectorArt? icon)
    {
        ArgumentNullException.ThrowIfNull(iconId);
        return _uiIcons.TryGetValue(iconId, out icon);
    }

    /// <inheritdoc/>
    public bool TryGetItem(uint itemId, [NotNullWhen(true)] out CompiledItemVectorArt? item)
    {
        if (itemId < (uint)_itemTable.Length && _itemTable[itemId] is { } found)
        {
            item = found;
            return true;
        }

        if (_overflowItems.TryGetValue(itemId, out item))
        {
            return true;
        }

        item = null;
        return false;
    }

    /// <inheritdoc/>
    public bool TryGetTreeSapling([NotNullWhen(true)] out CompiledPropArt? sapling)
    {
        sapling = _treeSapling;
        return sapling is not null;
    }

    /// <inheritdoc/>
    public bool TryGetProp(byte propType, [NotNullWhen(true)] out CompiledPropArt? prop)
    {
        if (propType < _propTable.Length && _propTable[propType] is { } found)
        {
            prop = found;
            return true;
        }

        if (_overflowProps.TryGetValue(propType, out prop))
        {
            return true;
        }

        prop = null;
        return false;
    }

    /// <inheritdoc/>
    public bool TryGetBiome(byte biomeId, [NotNullWhen(true)] out CompiledBiomeArt? biome)
    {
        if (biomeId < _biomeTable.Length && _biomeTable[biomeId] is { } found)
        {
            biome = found;
            return true;
        }

        if (_overflowBiomes.TryGetValue(biomeId, out biome))
        {
            return true;
        }

        biome = null;
        return false;
    }

    /// <inheritdoc/>
    public bool TryGetStructure(byte structureType, [NotNullWhen(true)] out CompiledStructureArt? structureArt)
    {
        if (structureType < _structureTable.Length && _structureTable[structureType] is { } found)
        {
            structureArt = found;
            return true;
        }

        if (_overflowStructures.TryGetValue(structureType, out structureArt))
        {
            return true;
        }

        structureArt = null;
        return false;
    }

    /// <inheritdoc/>
    public string GetBiomeDisplayName(byte biomeId) =>
        this.TryGetBiome(biomeId, out CompiledBiomeArt? biome)
            ? biome.DisplayName
            : ((BiomeType)biomeId).ToString();
}

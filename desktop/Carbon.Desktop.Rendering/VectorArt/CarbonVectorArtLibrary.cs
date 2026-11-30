// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Text.Json;
using Carbon.Desktop.Rendering.VectorArt.Animation;
using Carbon.Desktop.Rendering.VectorArt.Biomes;
using Carbon.Desktop.Rendering.VectorArt.Dtos;
using Carbon.Maps.Biomes;

namespace Carbon.Desktop.Rendering.VectorArt;

/// <summary>
/// File-backed <see cref="IVectorArtStore"/> implementation compiling external <c>.cvg.json</c> blueprints
/// into direct <c>O(1)</c> flat lookup tables using Native-AOT JSON serialization with zero raster image dependencies.
/// </summary>
public sealed class CarbonVectorArtLibrary : IVectorArtStore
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

    private int _monsterCount;
    private int _npcCount;
    private int _itemCount;
    private int _propCount;
    private CompiledPropArt? _treeSapling;
    private int _biomeCount;
    private int _structureCount;

    private CarbonVectorArtLibrary()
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
    /// Attempts to load external <c>.cvg.json</c> assets from <paramref name="hintDirectory"/> or discovered <c>resources/art</c>.
    /// </summary>
    public static CarbonVectorArtLibrary? LoadOrDefault(string? hintDirectory = null)
    {
        string? root = VectorArtValidator.TryFindArtRootDirectory(hintDirectory);
        return root is not null ? LoadFromDirectory(root) : null;
    }

    /// <summary>Loads and validates every blueprint declared in <c>catalog.cvg.json</c> under <paramref name="artRoot"/>.</summary>
    public static CarbonVectorArtLibrary LoadFromDirectory(string artRoot)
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

        CarbonVectorArtLibrary lib = new();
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

        return lib;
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

        structureArt = null;
        return false;
    }

    /// <inheritdoc/>
    public string GetBiomeDisplayName(byte biomeId) =>
        this.TryGetBiome(biomeId, out CompiledBiomeArt? biome)
            ? biome.DisplayName
            : ((BiomeType)biomeId).ToString();
}

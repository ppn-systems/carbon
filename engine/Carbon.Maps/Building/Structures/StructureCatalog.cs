// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Carbon.Contracts.Maps.Building;

namespace Carbon.Maps.Building.Structures;

/// <summary>
/// Read-only catalog of <see cref="StructureDefinition"/>s and global construction rules, loaded from
/// <c>resources/config/structures.json</c>. Parsing uses <see cref="JsonDocument"/> so it stays Native AOT safe.
/// </summary>
public sealed class StructureCatalog
{
    /// <summary>Manifest resource name of the embedded <c>structures.json</c>.</summary>
    public const string EmbeddedResourceName = "Carbon.Maps.Building.structures.json";

    private readonly Dictionary<StructureKind, StructureDefinition> _byType;

    private StructureCatalog(List<StructureDefinition> definitions, BuildingRules rules)
    {
        _byType = new Dictionary<StructureKind, StructureDefinition>(definitions.Count);
        HashSet<string> ids = new(definitions.Count, StringComparer.Ordinal);
        foreach (StructureDefinition definition in definitions)
        {
            if (!_byType.TryAdd(definition.Type, definition))
            {
                throw new FormatException($"Structure type {definition.Type} is defined more than once.");
            }

            if (!ids.Add(definition.Id))
            {
                throw new FormatException($"Structure id '{definition.Id}' is defined more than once.");
            }
        }

        this.Definitions = definitions.AsReadOnly();
        this.Rules = rules;
    }

    /// <summary>Gets every definition in file order.</summary>
    public IReadOnlyList<StructureDefinition> Definitions { get; }

    /// <summary>Gets the global construction rules (refund fractions, reach).</summary>
    public BuildingRules Rules { get; }

    /// <summary>Looks up a definition by structure type.</summary>
    /// <param name="type">The structure type.</param>
    /// <param name="definition">The definition, when found.</param>
    /// <returns><c>true</c> when the type is defined.</returns>
    public bool TryGet(StructureKind type, out StructureDefinition definition) =>
        _byType.TryGetValue(type, out definition!);

    /// <summary>
    /// Loads the catalog compiled into this assembly from <c>resources/config/structures.json</c>, so the server and
    /// every client share identical definitions without locating files at runtime.
    /// </summary>
    /// <returns>The parsed catalog.</returns>
    public static StructureCatalog LoadEmbedded()
    {
        using Stream stream = typeof(StructureCatalog).Assembly.GetManifestResourceStream(EmbeddedResourceName)
            ?? throw new InvalidOperationException($"Embedded resource '{EmbeddedResourceName}' is missing.");
        using StreamReader reader = new(stream);
        return Parse(reader.ReadToEnd());
    }

    /// <summary>Parses a catalog from JSON text.</summary>
    /// <param name="json">The JSON document.</param>
    /// <returns>The parsed catalog.</returns>
    /// <exception cref="FormatException">The document is malformed or references unknown enum values.</exception>
    public static StructureCatalog Parse(string json)
    {
        ArgumentNullException.ThrowIfNull(json);

        using JsonDocument document = JsonDocument.Parse(json);
        JsonElement root = document.RootElement;

        BuildingRules rules = StructureCatalogReader.ReadRules(root);
        return new StructureCatalog(StructureCatalogReader.ReadDefinitions(root), rules);
    }
}

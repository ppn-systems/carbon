// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.Json;
using Carbon.Data.Registry;
using Carbon.Progression.Serialization;

namespace Carbon.Progression.Skills;

/// <summary>
/// Stateless, AOT-safe loader for <c>skills.json</c> skill definitions (ADR-069).
/// Callers own the parsed registry instance per server config snapshot or client session.
/// </summary>
public static class SkillBookCatalog
{
    /// <summary>Config document base name without extension.</summary>
    public const string DocumentName = "skills";

    private const string EmbeddedResourceName = "Carbon.Progression.Config.skills.json";

    /// <summary>Gets the immutable built-in registry parsed from the embedded <c>skills.json</c> resource.</summary>
    public static DefinitionRegistry<ushort, SkillDefinition> Embedded { get; } = LoadEmbedded();

    /// <summary>Loads skills from the embedded <c>skills.json</c> resource.</summary>
    public static DefinitionRegistry<ushort, SkillDefinition> LoadEmbedded()
    {
        using Stream stream = typeof(SkillBookCatalog).Assembly.GetManifestResourceStream(EmbeddedResourceName)
            ?? throw new InvalidDataException($"Missing embedded resource '{EmbeddedResourceName}'.");
        using StreamReader reader = new(stream, Encoding.UTF8);
        return LoadFromJson(reader.ReadToEnd());
    }

    /// <summary>Parses and validates a <c>skills.json</c> document.</summary>
    public static DefinitionRegistry<ushort, SkillDefinition> LoadFromJson(string json)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(json);
        SkillCatalogDocument doc;
        try
        {
            doc = JsonSerializer.Deserialize(json, ProgressionJsonContext.Default.SkillCatalogDocument)
                ?? throw new InvalidDataException("skills.json deserialized to null.");
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException($"skills.json is malformed: {ex.Message}", ex);
        }

        if (doc.Skills.Count == 0)
        {
            throw new InvalidDataException("skills.json must declare at least one skill.");
        }

        List<SkillDefinition> defs = new(doc.Skills.Count);
        HashSet<ushort> seenIds = [];
        HashSet<string> seenCodes = new(StringComparer.Ordinal);
        for (int i = 0; i < doc.Skills.Count; i++)
        {
            SkillDefinitionDto dto = doc.Skills[i];
            SkillDefinition def = SkillDefinitionMapper.MapAndValidate(dto, i);
            if (!seenIds.Add(def.Id) || !seenCodes.Add(def.Code))
            {
                throw new InvalidDataException($"Duplicate skill id ({def.Id}) or code '{def.Code}' in skills.json.");
            }

            defs.Add(def);
        }

        return new DefinitionRegistry<ushort, SkillDefinition>(defs);
    }
}

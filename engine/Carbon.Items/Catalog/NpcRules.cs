// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Carbon.Items.Serialization;

namespace Carbon.Items.Catalog;

/// <summary>
/// Immutable, data-driven town NPC catalog loaded from <c>resources/config/npcs.json</c> (ADR-014).
/// </summary>
public sealed class NpcRules
{
    /// <summary>Config document name (<c>npcs.json</c>).</summary>
    public const string DocumentName = "npcs";

    /// <summary>Supported schema version.</summary>
    public const int CurrentSchemaVersion = 1;

    private const string EmbeddedResourceName = "Carbon.Items.Config.npcs.json";

    private readonly Dictionary<ushort, NpcArchetypeSpec> _byId;
    private readonly NpcArchetypeSpec _fallback;

    private NpcRules(Dictionary<ushort, NpcArchetypeSpec> byId, NpcArchetypeSpec fallback)
    {
        _byId = byId;
        _fallback = fallback;
    }

    /// <summary>Loads the build-time copy of <c>npcs.json</c> embedded in <c>Carbon.Items</c>.</summary>
    public static NpcRules LoadShippedDefaults()
    {
        using Stream stream = typeof(NpcRules).Assembly.GetManifestResourceStream(EmbeddedResourceName)
            ?? throw new InvalidDataException($"Missing embedded resource '{EmbeddedResourceName}'.");
        using StreamReader reader = new(stream);
        return LoadFromJson(reader.ReadToEnd());
    }

    /// <summary>Parses and validates <c>npcs.json</c>.</summary>
    public static NpcRules LoadFromJson(string json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            throw new InvalidDataException("npcs.json is empty.");
        }

        NpcCatalogDocument doc;
        try
        {
            doc = JsonSerializer.Deserialize(json, ItemsJsonContext.Default.NpcCatalogDocument)
                ?? throw new InvalidDataException("npcs.json deserialized to null.");
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException($"npcs.json is invalid JSON: {ex.Message}", ex);
        }

        if (doc.SchemaVersion != CurrentSchemaVersion)
        {
            throw new InvalidDataException($"npcs.json schemaVersion {doc.SchemaVersion} is unsupported (expected {CurrentSchemaVersion}).");
        }

        if (doc.Npcs.Count == 0)
        {
            throw new InvalidDataException("npcs.json must define at least one NPC.");
        }

        Dictionary<ushort, NpcArchetypeSpec> byId = new(doc.Npcs.Count);
        for (int i = 0; i < doc.Npcs.Count; i++)
        {
            NpcArchetypeSpec npc = doc.Npcs[i];
            if (npc.ArchetypeId == 0)
            {
                throw new InvalidDataException("npcs.json contains an NPC with archetypeId 0.");
            }

            if (string.IsNullOrWhiteSpace(npc.Name))
            {
                throw new InvalidDataException($"npcs.json NPC {npc.ArchetypeId} must have a non-empty name.");
            }

            if (!byId.TryAdd(npc.ArchetypeId, npc))
            {
                throw new InvalidDataException($"npcs.json contains duplicate archetypeId {npc.ArchetypeId}.");
            }
        }

        return new NpcRules(byId, doc.Npcs[0]);
    }

    /// <summary>Resolves the NPC spec for <paramref name="archetypeId"/> (defaults to the first entry).</summary>
    public NpcArchetypeSpec GetSpec(ushort archetypeId) =>
        _byId.TryGetValue(archetypeId, out NpcArchetypeSpec spec) ? spec : _fallback;
}

// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Text.Json;

namespace Carbon.Combat.Statuses.Config;

/// <summary>Reads <c>status_effects.json</c> into a validated <see cref="StatusEffectCatalog"/> (ADR-029 D1).</summary>
public static class StatusEffectLoader
{
    /// <summary>Parses and validates a <c>status_effects.json</c> payload.</summary>
    /// <param name="json">JSON object text.</param>
    /// <returns>The validated catalog.</returns>
    /// <exception cref="InvalidDataException">Thrown when the payload is empty, malformed or inconsistent.</exception>
    public static StatusEffectCatalog FromJson(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        StatusEffectsDocument document;
        try
        {
            document = JsonSerializer.Deserialize(json, StatusEffectsJsonContext.Default.StatusEffectsDocument)
                ?? throw new InvalidDataException($"{StatusEffectCatalog.FileName} is empty.");
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException($"{StatusEffectCatalog.FileName} is malformed: {ex.Message}", ex);
        }

        StatusEffectValidator.Validate(document);
        return new StatusEffectCatalog(document);
    }

    /// <summary>Loads the copy of <c>status_effects.json</c> embedded at build time (tests and config-less hosts).</summary>
    /// <returns>The shipped catalog.</returns>
    public static StatusEffectCatalog ShippedDefaults()
    {
        using Stream stream = typeof(StatusEffectLoader).Assembly.GetManifestResourceStream("Carbon.Combat.Config.status_effects.json")
            ?? throw new InvalidOperationException($"Embedded default config '{StatusEffectCatalog.FileName}' is missing.");
        using StreamReader reader = new(stream);
        return FromJson(reader.ReadToEnd());
    }
}

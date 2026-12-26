// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using Carbon.Contracts.Entities;
using Carbon.Desktop.Abstractions.World;

namespace Carbon.ScreenshotTool.Drivers;

/// <summary>
/// The value of <c>CARBON_CAPTURE_SUBJECT</c>: a kind, and after <c>monster:</c> the monster archetype ids it has to be one of.
/// </summary>
/// <param name="Text">The whole value, for messages.</param>
/// <param name="Kind">What is waited for.</param>
/// <param name="Species">The archetype ids wanted; <see langword="null"/> for any.</param>
internal sealed record SubjectName(string Text, string Kind, IReadOnlyList<ushort>? Species)
{
    private const string SpeciesPrefix = "monster:";

    /// <summary>Reads the value; ids that are no numbers leave a kind nothing knows.</summary>
    public static SubjectName Parse(string? value)
    {
        string text = value ?? string.Empty;
        if (!text.StartsWith(SpeciesPrefix, StringComparison.Ordinal))
        {
            return new SubjectName(text, text, Species: null);
        }

        string[] parts = text[SpeciesPrefix.Length..].Split(',');
        ushort[] species = new ushort[parts.Length];
        for (int i = 0; i < parts.Length; i++)
        {
            if (!ushort.TryParse(parts[i], NumberStyles.None, CultureInfo.InvariantCulture, out species[i]))
            {
                return new SubjectName(text, text, Species: null);
            }
        }

        return new SubjectName(text, "monster", species);
    }

    /// <summary>Gets whether <paramref name="archetype"/> is one of <paramref name="species"/>, or any is.</summary>
    public static bool IsOf(IReadOnlyList<ushort>? species, ushort archetype)
    {
        for (int i = 0; species is not null && i < species.Count; i++)
        {
            if (species[i] == archetype)
            {
                return true;
            }
        }

        return species is null;
    }

    /// <summary>Gets whether <paramref name="entity"/> is a monster to walk toward.</summary>
    public bool Takes(in RemoteEntityView entity) => entity.Kind == EntityKind.Monster && IsOf(this.Species, entity.ArchetypeId);
}

// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

namespace Carbon.Desktop.VectorArt.Compilation;

/// <summary>The one door to an art document on disk.</summary>
internal static class ArtDocument
{
    /// <summary>Reads a document that has to be there; <paramref name="kind"/> names it in a refusal.</summary>
    /// <exception cref="FileNotFoundException">No file is at <paramref name="filePath"/>.</exception>
    /// <exception cref="InvalidDataException">The file holds no document.</exception>
    public static T Read<T>(string filePath, ArtKind kind, JsonTypeInfo<T> type)
        where T : class
    {
        if (!File.Exists(filePath))
        {
            throw new FileNotFoundException($"{kind} file missing: {filePath}", filePath);
        }

        string json = File.ReadAllText(filePath);
        return (string.IsNullOrWhiteSpace(json) ? null : JsonSerializer.Deserialize(json, type))
            ?? throw new InvalidDataException($"{kind} document is empty: {filePath}");
    }

    /// <summary>Reads a document a pack may leave out; <see langword="null"/> without one.</summary>
    public static T? ReadIfAny<T>(string filePath, JsonTypeInfo<T> type)
        where T : class =>
        File.Exists(filePath) ? JsonSerializer.Deserialize(File.ReadAllText(filePath), type) : null;
}

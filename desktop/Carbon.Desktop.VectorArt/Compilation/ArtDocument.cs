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
    /// <exception cref="InvalidDataException">The file holds no document, or one that cannot be read.</exception>
    public static T Read<T>(string filePath, ArtKind kind, JsonTypeInfo<T> type)
        where T : class =>
        File.Exists(filePath)
            ? Parse(filePath, kind, type)
            : throw new FileNotFoundException($"{kind} file missing: {filePath}", filePath);

    /// <summary>Reads a document a pack may leave out; <see langword="null"/> without one.</summary>
    /// <exception cref="InvalidDataException">The file is there and holds no document, or one that cannot be read.</exception>
    public static T? ReadIfAny<T>(string filePath, ArtKind kind, JsonTypeInfo<T> type)
        where T : class =>
        File.Exists(filePath) ? Parse(filePath, kind, type) : null;

    private static T Parse<T>(string filePath, ArtKind kind, JsonTypeInfo<T> type)
        where T : class
    {
        string json = File.ReadAllText(filePath);
        try
        {
            return (string.IsNullOrWhiteSpace(json) ? null : JsonSerializer.Deserialize(json, type))
                ?? throw new InvalidDataException($"{kind} document is empty: {filePath}");
        }
        catch (JsonException ex)
        {
            // The message of the reader names the key and where it stands.
            throw new InvalidDataException($"{kind} document cannot be read: {filePath}: {ex.Message}", ex);
        }
    }
}

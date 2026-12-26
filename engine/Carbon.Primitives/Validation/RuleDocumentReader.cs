// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

namespace Carbon.Primitives.Validation;

/// <summary>Turns the text of a rule document into its data, the one way every document is refused (ADR-170).</summary>
public static class RuleDocumentReader
{
    /// <summary>Reads <paramref name="json"/> as <typeparamref name="T"/>.</summary>
    /// <param name="json">Document text.</param>
    /// <param name="type">Generated metadata of the document.</param>
    /// <param name="file">Document file name, for the message.</param>
    /// <param name="emptyMessage">The whole message for a document of <c>null</c>; <c>"&lt;file&gt; is empty."</c> when omitted.</param>
    /// <returns>The document.</returns>
    /// <exception cref="InvalidDataException">The text is malformed or empty.</exception>
    public static T Read<T>(string json, JsonTypeInfo<T> type, string file, string? emptyMessage = null)
        where T : class
    {
        T? document;
        try
        {
            document = JsonSerializer.Deserialize(json, type);
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException($"{file} is malformed: {ex.Message}", ex);
        }

        return document ?? throw new InvalidDataException(emptyMessage ?? $"{file} is empty.");
    }
}

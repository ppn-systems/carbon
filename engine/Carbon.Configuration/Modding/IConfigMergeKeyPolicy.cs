// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Configuration.Modding;

/// <summary>
/// Strategy determining whether a JSON array in a config document should merge elements by identity key or append
/// positionally (ADR-069).
/// </summary>
public interface IConfigMergeKeyPolicy
{
    /// <summary>
    /// Resolves the <see cref="JsonArrayKeySelector"/> for the target array property inside
    /// <paramref name="documentName"/>, or returns <see langword="false"/> to append positionally.
    /// </summary>
    bool TryResolveArrayKey(
        string documentName,
        string? parentPropertyName,
        string? propertyName,
        out JsonArrayKeySelector selector);
}

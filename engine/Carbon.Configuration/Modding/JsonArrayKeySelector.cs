// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Text.Json.Nodes;

namespace Carbon.Configuration.Modding;

/// <summary>
/// Immutable value object specifying how to extract a stable merge key from an object element inside a JSON array
/// (ADR-069).
/// </summary>
public readonly record struct JsonArrayKeySelector
{
    private readonly string _primaryProperty;
    private readonly string? _secondaryProperty;
    private readonly bool _composite;

    private JsonArrayKeySelector(string primaryProperty, string? secondaryProperty, bool composite)
    {
        _primaryProperty = primaryProperty;
        _secondaryProperty = secondaryProperty;
        _composite = composite;
    }

    /// <summary>Creates a selector that matches elements by a single scalar property.</summary>
    public static JsonArrayKeySelector ByProperty(string property)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(property);
        return new JsonArrayKeySelector(property, null, composite: false);
    }

    /// <summary>Creates a selector that reads <paramref name="primary"/>, falling back to <paramref name="secondary"/>.</summary>
    public static JsonArrayKeySelector Fallback(string primary, string secondary)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(primary);
        ArgumentException.ThrowIfNullOrWhiteSpace(secondary);
        return new JsonArrayKeySelector(primary, secondary, composite: false);
    }

    /// <summary>Creates a selector requiring both <paramref name="first"/> and <paramref name="second"/> scalar properties.</summary>
    public static JsonArrayKeySelector Composite(string first, string second)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(first);
        ArgumentException.ThrowIfNullOrWhiteSpace(second);
        return new JsonArrayKeySelector(first, second, composite: true);
    }

    /// <summary>Attempts to extract a non-empty key string from <paramref name="item"/>.</summary>
    public bool TryExtractKey(JsonObject item, out string key)
    {
        ArgumentNullException.ThrowIfNull(item);
        if (_composite)
        {
            if (TryReadScalar(item, _primaryProperty, out string first) &&
                _secondaryProperty is not null &&
                TryReadScalar(item, _secondaryProperty, out string second))
            {
                key = $"{first}|{second}";
                return true;
            }

            key = string.Empty;
            return false;
        }

        if (TryReadScalar(item, _primaryProperty, out key))
        {
            return true;
        }

        return _secondaryProperty is not null && TryReadScalar(item, _secondaryProperty, out key);
    }

    private static bool TryReadScalar(JsonObject obj, string property, out string value)
    {
        if (obj.TryGetPropertyValue(property, out JsonNode? node) && node is JsonValue jv)
        {
            value = jv.ToString();
            return !string.IsNullOrEmpty(value);
        }

        value = string.Empty;
        return false;
    }
}

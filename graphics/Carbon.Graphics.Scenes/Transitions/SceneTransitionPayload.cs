// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;

namespace Carbon.Graphics.Scenes.Transitions;

/// <summary>
/// Carries typed data payloads across scene transitions without relying on static global variables.
/// </summary>
public sealed class SceneTransitionPayload
{
    private readonly Dictionary<string, object> _entries = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Initializes a new empty instance of the <see cref="SceneTransitionPayload"/> class.
    /// </summary>
    public SceneTransitionPayload()
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="SceneTransitionPayload"/> class with an initial key-value pair.
    /// </summary>
    /// <param name="key">The payload parameter key.</param>
    /// <param name="value">The payload value.</param>
    public SceneTransitionPayload(string key, object value)
    {
        ArgumentException.ThrowIfNullOrEmpty(key, nameof(key));
        ArgumentNullException.ThrowIfNull(value, nameof(value));
        _entries[key] = value;
    }
}

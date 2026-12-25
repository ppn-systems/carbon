// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;

namespace Carbon.Desktop.Abstractions.Configuration;

/// <summary>The settings that are no matter of the screen, the sound or the keys.</summary>
public sealed class GeneralSettings : IPlayerFileGroup
{
    private string _language = string.Empty;

    /// <summary>
    /// Gets or sets the chosen UI language code (empty = default). <c>CARBON_LANG</c> overrides it at startup (ADR-023 D3).
    /// </summary>
    public string Language
    {
        get => _language;
        set => _language = value?.Trim() ?? string.Empty;
    }

    /// <inheritdoc/>
    public string Prefix => "general";

    /// <inheritdoc/>
    public bool TryRead(string name, string value)
    {
        if (name != "language")
        {
            return false;
        }

        this.Language = value;
        return true;
    }

    /// <inheritdoc/>
    public IEnumerable<(string Name, string Value)> Entries() => [("language", this.Language)];
}

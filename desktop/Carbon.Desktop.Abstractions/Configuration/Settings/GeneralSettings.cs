// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Desktop.Abstractions.Configuration.Profiles;

namespace Carbon.Desktop.Abstractions.Configuration.Settings;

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

    /// <summary>Gets or sets whether a local world pauses while the window is left or minimised (ADR-199 D3).</summary>
    public bool PauseWhenAway { get; set; } = true;

    /// <inheritdoc/>
    public string Prefix => "general";

    /// <inheritdoc/>
    public bool TryRead(string name, string value)
    {
        switch (name)
        {
            case "language":
                this.Language = value;
                return true;
            case "pause_when_away":
                this.PauseWhenAway = !string.Equals(value, "false", System.StringComparison.OrdinalIgnoreCase);
                return true;
            default:
                return false;
        }
    }

    /// <inheritdoc/>
    public IEnumerable<(string Name, string Value)> Entries() =>
        [("language", this.Language), ("pause_when_away", this.PauseWhenAway ? "true" : "false")];
}

// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace Carbon.Progression.Races;

/// <summary>
/// One choice of an appearance option (ADR-042). A choice either recolours the rig shapes tagged with the option's role
/// (<see cref="Colors"/>), or shows the named vector part of the rig (<see cref="Part"/>). Never both.
/// </summary>
public sealed record AppearanceChoiceDefinition
{
    /// <summary>Gets the localization key of the choice's name.</summary>
    [JsonInclude]
    public string NameKey { get; internal set; } = string.Empty;

    /// <summary>Gets the palette, <c>#RRGGBB</c> strings: base first, then shades (e.g. shadow, highlight).</summary>
    [JsonInclude]
    public IReadOnlyList<string> Colors { get; internal set; } = [];

    /// <summary>Gets the rig part name this choice shows, or <see langword="null"/> for a palette choice.</summary>
    public string? Part { get; init; }

    /// <summary>Gets the parsed palette as <c>0xRRGGBB</c> values; filled by <see cref="RaceCompiler"/>.</summary>
    [JsonIgnore]
    [JsonInclude]
    public IReadOnlyList<uint> Rgb { get; internal set; } = [];
}

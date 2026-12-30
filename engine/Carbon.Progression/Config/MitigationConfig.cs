// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Text.Json.Serialization;

namespace Carbon.Progression.Config;

/// <summary>Diminishing-returns curves for defense, magic resist and evasion.</summary>
public sealed class MitigationConfig
{
    /// <summary>Gets the defense curve (physical hits).</summary>
    [JsonInclude]
    public MitigationCurve Physical { get; internal set; } = new();

    /// <summary>Gets the magic resist curve (magical hits).</summary>
    [JsonInclude]
    public MitigationCurve Magical { get; internal set; } = new();

    /// <summary>Gets the evasion curve (dodge chance against any hit).</summary>
    [JsonInclude]
    public MitigationCurve Evasion { get; internal set; } = new() { K = 100f, PerAttackerLevel = 2f, Cap = 0.3f };
}

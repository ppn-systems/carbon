// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Text.Json.Serialization;

namespace Carbon.Progression.Config;

/// <summary>
/// What kills pay far up the way (ADR-186): above <see cref="FromStage"/> a reward grows by <see cref="GrowthPerStage"/>
/// for each stage, the stage being the lower of the monster's and the payee's. At and below it nothing changes.
/// </summary>
public sealed class FarStagesConfig
{
    /// <summary>Gets the highest stage that pays no more.</summary>
    [JsonRequired, JsonInclude]
    public int FromStage { get; internal set; }

    /// <summary>Gets the share a reward grows by for each stage above <see cref="FromStage"/>.</summary>
    [JsonRequired, JsonInclude]
    public float GrowthPerStage { get; internal set; }
}

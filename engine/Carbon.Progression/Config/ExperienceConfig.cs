// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace Carbon.Progression.Config;

/// <summary>The experience curve and the kill experience formula.</summary>
public sealed class ExperienceConfig
{
    /// <summary>Gets the experience curve anchors, strictly increasing in level and experience.</summary>
    [JsonRequired, JsonInclude]
    public IReadOnlyList<XpAnchor> XpToNext { get; internal set; } = [];

    /// <summary>Gets the kill experience formula.</summary>
    [JsonRequired, JsonInclude]
    public KillExperienceConfig Kill { get; internal set; } = new();
}

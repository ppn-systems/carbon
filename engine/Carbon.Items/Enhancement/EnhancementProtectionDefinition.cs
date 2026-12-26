// Copyright (c) 2026 PPN Systems. All rights reserved.


using System.Text.Json.Serialization;

namespace Carbon.Items.Enhancement;

/// <summary>One <c>protections[]</c> entry: a scroll spent on an attempt to soften a failure.</summary>
public sealed record EnhancementProtectionDefinition
{
    /// <summary>Gets the item code of the scroll.</summary>
    [JsonInclude]
    public string Item { get; internal set; } = string.Empty;

    /// <summary>Gets whether a downgrade becomes no change.</summary>
    public bool PreventsDowngrade { get; init; }

    /// <summary>Gets whether destruction is prevented (it becomes a downgrade, or no change when downgrades are prevented too).</summary>
    public bool PreventsDestroy { get; init; }
}

// Copyright (c) 2026 PPN Systems. All rights reserved.


namespace Carbon.Items.Enhancement;

/// <summary>One <c>protections[]</c> entry: a scroll spent on an attempt to soften a failure.</summary>
public sealed record EnhancementProtectionDefinition
{
    /// <summary>Gets or sets the item code of the scroll.</summary>
    public string Item { get; set; } = string.Empty;

    /// <summary>Gets or sets whether a downgrade becomes no change.</summary>
    public bool PreventsDowngrade { get; set; }

    /// <summary>Gets or sets whether destruction is prevented (it becomes a downgrade, or no change when downgrades are prevented too).</summary>
    public bool PreventsDestroy { get; set; }
}

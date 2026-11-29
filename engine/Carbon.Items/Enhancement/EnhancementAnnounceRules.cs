// Copyright (c) 2026 PPN Systems. All rights reserved.


namespace Carbon.Items.Enhancement;

/// <summary>When an attempt is broadcast to the whole world.</summary>
public sealed record EnhancementAnnounceRules
{
    /// <summary>Gets or sets the lowest level reached by a success that is announced (<c>0</c> disables).</summary>
    public int SuccessMinLevel { get; set; }

    /// <summary>Gets or sets whether a destroyed item is announced.</summary>
    public bool Destroyed { get; set; }
}

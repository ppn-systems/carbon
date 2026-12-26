// Copyright (c) 2026 PPN Systems. All rights reserved.


namespace Carbon.Items.Enhancement;

/// <summary>When an attempt is broadcast to the whole world.</summary>
public sealed record EnhancementAnnounceRules
{
    /// <summary>Gets the lowest level reached by a success that is announced (<c>0</c> disables).</summary>
    public int SuccessMinLevel { get; init; }

    /// <summary>Gets whether a destroyed item is announced.</summary>
    public bool Destroyed { get; init; }
}

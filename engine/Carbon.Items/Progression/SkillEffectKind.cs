// Copyright (c) 2026 PPN Systems. All rights reserved.


namespace Carbon.Items.Progression;

/// <summary>Execution behavior kind for an active character skill.</summary>
public enum SkillEffectKind : byte
{
    /// <summary>Spatial arc/circle strike hitting monsters in range and orientation.</summary>
    ArcStrike = 0,

    /// <summary>Self-targeted health &amp; stamina restoration aura.</summary>
    SelfRestore = 1,
}

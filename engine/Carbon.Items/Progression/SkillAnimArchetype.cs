// Copyright (c) 2026 PPN Systems. All rights reserved.


namespace Carbon.Items.Progression;

/// <summary>Client presentation animation &amp; VFX archetype decoupled from numeric skill IDs.</summary>
public enum SkillAnimArchetype : byte
{
    /// <summary>360-degree spinning slash ring.</summary>
    SpinSlash = 0,

    /// <summary>Directional arcane cone wave.</summary>
    ArcaneWave = 1,

    /// <summary>Self healing/stamina burst aura.</summary>
    SelfAura = 2,
}

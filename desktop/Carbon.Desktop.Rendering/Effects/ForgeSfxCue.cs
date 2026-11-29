// Copyright (c) 2026 PPN Systems. All rights reserved.


namespace Carbon.Desktop.Rendering.Effects;

/// <summary>Sound cues raised by <see cref="ForgeEnhancementVfx"/> for an audio layer (none is wired yet).</summary>
public enum ForgeSfxCue : byte
{
    /// <summary>The player pressed Forge: the hammer starts charging.</summary>
    ChargeStart = 0,

    /// <summary>The hammer hits the item.</summary>
    HammerStrike = 1,

    /// <summary>Success: a bright chime.</summary>
    SuccessChime = 2,

    /// <summary>No change: a dull clank.</summary>
    DullClank = 3,

    /// <summary>Downgrade: the item cracks.</summary>
    Crack = 4,

    /// <summary>Destroyed: the item shatters.</summary>
    Shatter = 5,
}

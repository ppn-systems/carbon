// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Graphics.Audio.Mixing;

/// <summary>Mixer buses every cue routes through (ADR-057). Each bus gain is multiplied by <see cref="Master"/>.</summary>
public enum AudioBus : byte
{
    /// <summary>Master bus: scales every other bus.</summary>
    Master = 0,

    /// <summary>Background music (streamed, crossfaded).</summary>
    Music = 1,

    /// <summary>Gameplay sound effects (combat, world, systems).</summary>
    Sfx = 2,

    /// <summary>Looping biome / weather ambience beds (streamed, crossfaded).</summary>
    Ambience = 3,

    /// <summary>Interface clicks, hovers, modal and notification sounds.</summary>
    Ui = 4,
}

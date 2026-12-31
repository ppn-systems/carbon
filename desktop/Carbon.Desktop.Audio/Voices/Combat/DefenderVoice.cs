// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Audio.Voices.World;

namespace Carbon.Desktop.Audio.Voices.Combat;

/// <summary>What <see cref="ActorVoices"/> knows about the one that was hit.</summary>
internal enum DefenderVoice
{
    /// <summary>Never seen, or a monster without a family: the caller uses the general monster cues.</summary>
    Unknown,

    /// <summary>A creature with a family: its voice was handled.</summary>
    Creature,

    /// <summary>Another player.</summary>
    Player,
}

// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;

namespace Carbon.Desktop.Audio.Playback;

/// <summary>A looping sound in the world (a campfire, a furnace, the rain), kept running through <see cref="GameAudio.Keep"/>.</summary>
internal sealed class SoundLoop(string cueId)
{
    public string CueId { get; } = cueId;

    public Vector2 Position { get; set; }

    /// <summary>Gets or sets the voice that plays it now; none while it could not start.</summary>
    public SoundHandle Voice { get; set; }

    public bool IsRunning { get; set; }
}

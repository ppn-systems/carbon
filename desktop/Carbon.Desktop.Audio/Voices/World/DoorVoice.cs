// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Audio.Environment;
using Carbon.Desktop.Audio.Playback;

namespace Carbon.Desktop.Audio.Voices.World;

/// <summary>Doors that opened or shut, each heard from where it stands.</summary>
internal sealed class DoorVoice(GameAudio audio)
{
    /// <summary>Plays the doors of this frame.</summary>
    public void Update(ReadOnlyMemory<DoorMove> moved)
    {
        ReadOnlySpan<DoorMove> doors = moved.Span;
        for (int i = 0; i < doors.Length; i++)
        {
            audio.PlayAt(WorldSoundCues.DoorCue(doors[i].Opened), doors[i].Position);
        }
    }
}

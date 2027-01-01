// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.App.Abstractions.Events;
using Carbon.App.Audio.Playback;

namespace Carbon.App.Audio.Voices.World;

/// <summary>The effect sheets that are heard where they appear; a silent one is not.</summary>
internal sealed class SheetVoice(GameAudio audio)
{
    /// <summary>Voices a sheet, if it has a sound.</summary>
    public void Appeared(in WorldVfxEvent sheet)
    {
        if (!sheet.Silent && WorldSoundCues.VfxCue(sheet.ClipId) is { } cue)
        {
            audio.PlayAt(cue, sheet.Position);
        }
    }
}

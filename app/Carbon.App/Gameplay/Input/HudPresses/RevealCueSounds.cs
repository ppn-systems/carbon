// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.App.Audio.Playback;
using Carbon.App.Hud.Reveal;

namespace Carbon.App.Gameplay.Input.HudPresses;

/// <summary>Plays the cues the reveal raised (ADR-230 D6).</summary>
internal static class RevealCueSounds
{
    public static void Play(HudReveal reveal, GameAudio? audio)
    {
        RevealCue cues = reveal.Show.TakeCues();
        if (cues == RevealCue.None || audio is null)
        {
            return;
        }

        if ((cues & RevealCue.Shake) != 0)
        {
            audio.Play(AudioCueIds.BuildPlace);
        }

        if ((cues & RevealCue.Burst) != 0)
        {
            audio.Play(AudioCueIds.FireworkBurst);
        }

        if ((cues & RevealCue.Tick) != 0)
        {
            audio.Play(AudioCueIds.UiHover);
        }

        if ((cues & RevealCue.Rise) != 0)
        {
            audio.Play(AudioCueIds.ForgeCharge);
        }

        // One stop a frame: the rare one is the louder news.
        if ((cues & RevealCue.RareStop) != 0)
        {
            audio.Play(AudioCueIds.ForgeSuccess);
        }
        else if ((cues & RevealCue.Stop) != 0)
        {
            audio.Play(AudioCueIds.LootItem);
        }
    }
}

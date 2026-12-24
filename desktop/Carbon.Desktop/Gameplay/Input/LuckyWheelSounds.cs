// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Audio;
using Carbon.Desktop.Hud.Windows;

namespace Carbon.Desktop.Gameplay.Input;

/// <summary>Plays the cues the Lucky Wheel window raised while it drew (ADR-082).</summary>
internal static class LuckyWheelSounds
{
    public static void Play(LuckyWheelWindow wheel, GameAudio? audio)
    {
        wheel.ConsumeLuckyWheelAudio(
            out bool pegTick,
            out bool spinStarted,
            out bool spinLanded,
            out bool jackpotLanded,
            out bool spinRefused);
        if (spinStarted)
        {
            audio?.Play(AudioCueIds.EnchantRoll);
        }

        if (pegTick)
        {
            audio?.Play(AudioCueIds.UiHover);
        }

        if (spinLanded)
        {
            audio?.Play(jackpotLanded ? AudioCueIds.ForgeSuccess : AudioCueIds.EnchantSuccess);
        }

        if (spinRefused)
        {
            audio?.Play(AudioCueIds.UiError);
        }
    }
}

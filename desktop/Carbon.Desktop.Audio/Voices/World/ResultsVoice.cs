// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.Audio;
using Carbon.Desktop.Audio.Playback;
using Carbon.Desktop.Audio.Tracking;

namespace Carbon.Desktop.Audio.Voices.World;

/// <summary>Windows and the answers to the hero: opening and closing, pings, enchanting, repairing, forging and trading.</summary>
internal sealed class ResultsVoice(GameAudio audio)
{
    /// <summary>Plays what this frame's windows and results bring.</summary>
    public void Update(in WindowResults now, in WindowResults before)
    {
        if (now.WindowSerial != before.WindowSerial)
        {
            audio.Play(WorldSoundCues.WindowCue(now.Open));
        }

        if (now.PingSerial != before.PingSerial)
        {
            audio.Play(AudioCueIds.UiNotify);
        }

        if (now.EnchantSerial != before.EnchantSerial)
        {
            audio.Play(AudioCueIds.EnchantRoll);
            audio.Play(WorldSoundCues.EnchantCue(now.Enchanted));
        }

        if (now.RepairSerial != before.RepairSerial)
        {
            audio.Play(WorldSoundCues.RepairCue(now.Repaired));
        }
    }

    /// <summary>Voices a forge animation beat.</summary>
    public void Forge(ForgeSfxCue cue) => audio.Play(WorldSoundCues.ForgeCue(cue));

    /// <summary>Voices a player-to-player trade moment.</summary>
    public void PlayerTrade(PlayerTradeSfxCue cue) => audio.Play(WorldSoundCues.PlayerTradeCue(cue));

    /// <summary>Voices a toast.</summary>
    public void Notify() => audio.Play(AudioCueIds.UiNotify);

    /// <summary>Voices a refusal.</summary>
    public void Refuse() => audio.Play(AudioCueIds.UiError);
}

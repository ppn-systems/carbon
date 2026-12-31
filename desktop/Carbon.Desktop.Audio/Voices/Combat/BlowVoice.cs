// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.Events;
using Carbon.Desktop.Audio.Playback;
using Carbon.Desktop.Audio.Voices.World;

namespace Carbon.Desktop.Audio.Voices.Combat;

/// <summary>The blows: what a strike that lands sounds like, to whoever takes or deals it. Allocation-free.</summary>
internal sealed class BlowVoice(GameAudio audio, ActorVoices actors, BossVoice boss, MusicVoice music)
{
    /// <summary>Voices one blow, and tells the music when the hero took part in it.</summary>
    public void Landed(in StrikeImpactEvent hit)
    {
        if (hit.IsLocalVictim)
        {
            music.Fought();
            audio.Play(AudioCueIds.PlayerHurt);
            return;
        }

        if (hit.IsLocalAttacker)
        {
            music.Fought();
            audio.PlayAt(hit.IsCritical ? AudioCueIds.Crit : AudioCueIds.Hit, hit.WorldPosition);
        }

        DefenderVoice defender = actors.Hit(hit.DefenderNetworkId, hit.WorldPosition, hit.IsKilled);
        if (defender == DefenderVoice.Player)
        {
            audio.PlayAt(AudioCueIds.OtherPlayerHurt, hit.WorldPosition);
        }
        else if (defender == DefenderVoice.Unknown && !hit.IsLocalAttacker)
        {
            audio.PlayAt(AudioCueIds.MonsterHurt, hit.WorldPosition);
        }

        if (hit.IsKilled && !boss.Dies(hit.DefenderNetworkId, hit.WorldPosition) && defender == DefenderVoice.Unknown)
        {
            audio.PlayAt(AudioCueIds.MonsterDeath, hit.WorldPosition);
        }
    }
}

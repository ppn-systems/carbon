// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Audio.Playback;
using Carbon.Desktop.Audio.Tracking;

namespace Carbon.Desktop.Audio.Voices.World;

/// <summary>What is won: a level, gold, diamonds and things in the bag. Gold that moves at the trader's is a trade.</summary>
internal sealed class SpoilsVoice(GameAudio audio)
{
    /// <summary>Plays what this frame's purse brings.</summary>
    public void Update(in HeroPurse now, in HeroPurse before, in WindowResults results)
    {
        if (before.Level > 0 && now.Level > before.Level)
        {
            audio.Play(AudioCueIds.LevelUp);
        }

        if (now.Gold != before.Gold)
        {
            if (results.Trader)
            {
                audio.Play(WorldSoundCues.TradeCue(now.Gold < before.Gold));
            }
            else if (now.Gold > before.Gold)
            {
                audio.Play(AudioCueIds.LootGold);
            }
        }

        if (now.Diamonds > before.Diamonds)
        {
            audio.Play(AudioCueIds.LootDiamond);
        }

        if (now.BagItems > before.BagItems && !results.Open && now.Gold == before.Gold)
        {
            audio.Play(AudioCueIds.LootItem);
        }
    }
}

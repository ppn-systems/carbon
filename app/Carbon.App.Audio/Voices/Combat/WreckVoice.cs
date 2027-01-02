// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.App.Abstractions.Events;
using Carbon.App.Audio.Playback;
using Carbon.Maps.Data;

namespace Carbon.App.Audio.Voices.Combat;

/// <summary>What is struck and breaks: ore, trees, bushes, structures and items.</summary>
internal sealed class WreckVoice(GameAudio audio)
{
    /// <summary>Voices a hit on a prop or a structure.</summary>
    public void Impact(in PropImpactEvent impact, bool isLocalStrike)
    {
        if (impact.WasTierBlocked)
        {
            if (isLocalStrike)
            {
                audio.Play(AudioCueIds.UiError);
            }

            return;
        }

        if (impact.Category == PropCategory.Structure && impact.IsDestroyed)
        {
            audio.PlayAt(AudioCueIds.BuildBreak, impact.WorldPosition);
            return;
        }

        if (impact.Category == PropCategory.Structure && !isLocalStrike)
        {
            audio.PlayAt(AudioCueIds.StructureSiegeHit, impact.WorldPosition);
            return;
        }

        audio.PlayAt(WorldSoundCues.HarvestCue(impact.Category, impact.PropType, impact.Material), impact.WorldPosition);

        // A felled tree is heard to break when it meets the ground.
        if (impact.IsDestroyed && !(MapProp.IsTree(impact.PropType) && impact.Previous.IsFullStage))
        {
            // A great rock splits with a sound of its own, the same whatever comes out.
            audio.PlayAt(impact.PropType == MapPropKind.GreatRock ? AudioCueIds.RockSplit : AudioCueIds.HarvestBreak, impact.WorldPosition);
        }
    }

    /// <summary>Voices a stage that broke off a motherlode: stone giving way and, when it wakes a pack, a rumble.</summary>
    public void StageBroke(Vector2 position, bool wakesPack)
    {
        audio.PlayAt(AudioCueIds.BuildBreak, position);
        audio.PlayAt(AudioCueIds.HarvestBreak, position);
        if (wakesPack)
        {
            audio.PlayAt(AudioCueIds.ThunderRoll, position);
        }
    }

    /// <summary>Voices a felled tree that met the ground.</summary>
    public void TreeLanded(Vector2 position) => audio.PlayAt(AudioCueIds.HarvestBreak, position);

    /// <summary>Voices an item that broke.</summary>
    public void ItemBroke(in ItemBreakEvent itemBreak) => audio.PlayAt(AudioCueIds.ForgeCrack, itemBreak.WorldPosition);
}

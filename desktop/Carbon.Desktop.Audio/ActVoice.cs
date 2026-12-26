// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Entities;
using Carbon.Desktop.Abstractions.World.Combat;

namespace Carbon.Desktop.Audio;

/// <summary>What the hero's hands do: a swing or a cast as it starts, the hammer when it lands (ADR-135).</summary>
internal sealed class ActVoice(GameAudio audio)
{
    /// <summary>Plays the act that this frame brings.</summary>
    public void Update(in HeroStance now, in HeroStance before)
    {
        ActionState action = now.Action;
        if (IsHeard(in action, before.Action) && WorldSoundCues.ActionCue(action.Kind, now.Consumed, action.OnTile) is { } cue)
        {
            audio.Play(cue);
        }
    }

    private static bool IsNewAction(in ActionState now, in ActionState before) =>
        now.IsActive && (!before.IsActive || now.Kind != before.Kind || now.ComboStep != before.ComboStep || now.RemainingSeconds > before.RemainingSeconds + 0.01f);

    private static bool IsHeard(in ActionState action, in ActionState before)
    {
        bool fresh = IsNewAction(in action, in before);
        if (ActAnimations.ActOf(action.Kind) != PlayerAct.Hammer)
        {
            return fresh;
        }

        float contact = ActPicture.ContactFraction(action.Kind, action.Mends);
        return action.IsActive && action.Progress >= contact && (fresh || before.Progress < contact);
    }
}

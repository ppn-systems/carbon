// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Abstractions.World.Combat;
using Carbon.Desktop.Audio.Creatures;
using Carbon.Desktop.Audio.Playback;
using Carbon.Desktop.Audio.Tracking;
using Carbon.Maps.Hydrology;

namespace Carbon.Desktop.Audio.Voices.Combat;

/// <summary>What the hero's hands do: a swing or a cast as it starts, an act of the hands at its contact (ADR-135).</summary>
internal sealed class ActVoice(GameAudio audio)
{
    /// <summary>Plays the act that this frame brings.</summary>
    public void Update(in HeroStance now, in HeroStance before, float tileSize, float dt)
    {
        ActionState action = now.Action;
        if (IsHeard(in now, in before, tileSize, dt) && WorldSoundCues.ActionCue(action.Kind, now.Consumed, action.OnTile) is { } cue)
        {
            audio.Play(cue);
        }
    }

    private static bool IsNewAction(in ActionState now, in ActionState before) =>
        now.IsActive && (!before.IsActive || now.Kind != before.Kind || now.ComboStep != before.ComboStep || now.RemainingSeconds > before.RemainingSeconds + 0.01f);

    private static bool IsHeard(in HeroStance now, in HeroStance before, float tileSize, float dt)
    {
        ActionState action = now.Action;
        bool fresh = IsNewAction(in action, before.Action);
        if (!ActPicture.IsAct(action.Kind))
        {
            return fresh;
        }

        float from = fresh ? 0f : before.Action.Progress;
        if (!action.IsActive || !ActPicture.PassesContact(action.Kind, action.Mends, from, action.Progress))
        {
            return false;
        }

        Vector2 moved = now.Position - before.Position;
        bool walking = dt > 0f && !Stride.IsLeap(moved.Length(), tileSize) && ActorGait.IsDrawnWalking(moved / dt);
        return ActPicture.IsShown(action.Kind, walking, now.Aboard || now.Mount != 0 || now.Swim != SwimState.Walking);
    }
}

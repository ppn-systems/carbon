// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Entities.Presence;
using Carbon.Desktop.Rendering.World.Actors.Badges;

namespace Carbon.Desktop.Rendering.World.Actors.Poses;

/// <summary>
/// The signs that stand on bodies: each grows in over <see cref="GrowSeconds"/> when its effect comes and leaves over
/// <see cref="LeaveSeconds"/> when it goes. At most <see cref="Capacity"/> bodies are remembered; the one unseen longest
/// gives way.
/// </summary>
internal sealed class BodySigns
{
    /// <summary>Seconds a sign takes to stand whole.</summary>
    public const float GrowSeconds = 0.1f;

    /// <summary>Seconds a sign takes to leave.</summary>
    public const float LeaveSeconds = 0.2f;

    /// <summary>Most bodies remembered.</summary>
    public const int Capacity = 64;

    private readonly Body[] _bodies = new Body[Capacity];
    private int _count;
    private uint _frame;
    private float _dt;

    /// <summary>Starts a frame that lasts <paramref name="dt"/> seconds.</summary>
    public void Advance(float dt)
    {
        _frame++;
        _dt = MathF.Max(0f, dt);
    }

    /// <summary>
    /// Gets how far the signs of body <paramref name="id"/>, which now carries <paramref name="effects"/>, stand this frame.
    /// Ask once a frame for each body.
    /// </summary>
    public SignLevels Of(ulong id, ActorVisualEffectMask effects)
    {
        int slot = this.SlotOf(id);
        // A body not seen a frame ago starts afresh.
        SignLevels before = slot >= 0 && _frame - _bodies[slot].Frame <= 1 ? _bodies[slot].Levels : default;
        SignLevels now = new(
            this.Step(before.Frost, effects, ActorVisualEffectMask.Frostbite),
            this.Step(before.Burning, effects, ActorVisualEffectMask.Burning),
            this.Step(before.Poisoned, effects, ActorVisualEffectMask.Poisoned),
            this.Step(before.Bleeding, effects, ActorVisualEffectMask.Bleeding),
            this.Step(before.Stunned, effects, ActorVisualEffectMask.Stunned),
            this.Step(before.Weakened, effects, ActorVisualEffectMask.Weakened),
            this.Step(before.Blinded, effects, ActorVisualEffectMask.Blinded));
        if (slot < 0)
        {
            if (now.Shown == 0)
            {
                return now;
            }

            slot = _count < Capacity ? _count++ : this.Unseen();
        }

        _bodies[slot] = new Body(id, _frame, now);
        return now;
    }

    private float Step(float level, ActorVisualEffectMask effects, ActorVisualEffectMask one) => (effects & one) != 0
        ? MathF.Min(1f, level + (_dt / GrowSeconds))
        : MathF.Max(0f, level - (_dt / LeaveSeconds));

    private int SlotOf(ulong id)
    {
        for (int i = 0; i < _count; i++)
        {
            if (_bodies[i].Id == id)
            {
                return i;
            }
        }

        return -1;
    }

    private int Unseen()
    {
        int oldest = 0;
        for (int i = 1; i < _count; i++)
        {
            if (_bodies[i].Frame < _bodies[oldest].Frame)
            {
                oldest = i;
            }
        }

        return oldest;
    }

    private readonly record struct Body(ulong Id, uint Frame, SignLevels Levels);
}

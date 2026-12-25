// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.World.Combat;

namespace Carbon.Desktop.Rendering.Effects;

/// <summary>Says, once per act and actor, the frame in which the act reaches its contact. Fixed size.</summary>
internal sealed class ActContactClock
{
    private const int Capacity = 64;

    private readonly ulong[] _actors = new ulong[Capacity];
    private readonly ActionAnimationKind[] _kinds = new ActionAnimationKind[Capacity];
    private readonly float[] _progress = new float[Capacity];
    private readonly bool[] _used = new bool[Capacity];
    private int _next;

    /// <summary>Takes where <paramref name="actor"/>'s action is; true in the frame it passes the contact.</summary>
    public bool Reaches(ulong actor, in ActionState action)
    {
        int slot = this.SlotOf(actor);
        bool sameAct = slot >= 0 && _kinds[slot] == action.Kind && action.Progress >= _progress[slot];
        if (slot < 0)
        {
            slot = _next;
            _next = (_next + 1) % Capacity;
            _actors[slot] = actor;
            _used[slot] = true;
        }

        float before = sameAct ? _progress[slot] : 0f;
        _kinds[slot] = action.IsActive ? action.Kind : ActionAnimationKind.None;
        _progress[slot] = action.IsActive ? action.Progress : 0f;
        float contact = ActPicture.ContactFraction(action.Kind, action.Mends);
        return action.IsActive && contact > 0f && before < contact && action.Progress >= contact;
    }

    private int SlotOf(ulong actor)
    {
        for (int i = 0; i < Capacity; i++)
        {
            if (_used[i] && _actors[i] == actor)
            {
                return i;
            }
        }

        return -1;
    }
}

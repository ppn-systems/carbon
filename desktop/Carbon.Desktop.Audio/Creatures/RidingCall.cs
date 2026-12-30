// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Audio.Creatures;

/// <summary>
/// Tells when one rider has just called an animal: from on foot to riding, at most once in
/// <see cref="QuietSeconds"/>. The first look at a rider is no news.
/// </summary>
internal struct RidingCall
{
    /// <summary>Seconds after a call in which the same rider calls no other.</summary>
    public const float QuietSeconds = 1.5f;

    private ushort _mount;
    private bool _seen;
    private float _quiet;

    /// <summary>Looks at what the rider rides now (0 on foot) and returns whether an animal was just called.</summary>
    public bool Take(ushort mount, float dt)
    {
        _quiet -= dt;
        bool called = _seen && _mount == 0 && mount != 0 && _quiet <= 0f;
        _mount = mount;
        _seen = true;
        if (called)
        {
            _quiet = QuietSeconds;
        }

        return called;
    }

    /// <summary>Makes the next look a first one.</summary>
    public void Forget() => _seen = false;
}

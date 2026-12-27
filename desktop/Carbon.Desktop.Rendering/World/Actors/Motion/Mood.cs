// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.World;

namespace Carbon.Desktop.Rendering.World.Actors.Motion;

/// <summary>
/// The rule that reads one monster's mood from its gait, its health, its attacks and the nearest living player
/// (ADR-179 D6). The server has no state of searching and sends no mood, so a wrong reading costs a gesture and no more.
/// </summary>
internal struct Mood
{
    /// <summary>Seconds it has to be calm in view before it can notice anybody.</summary>
    public const float CalmSeconds = 0.5f;

    /// <summary>How near in world units a player it runs at must be for the start to be drawn.</summary>
    public const float NoticeWithin = 400f;

    /// <summary>Seconds of the start of one that has noticed.</summary>
    public const float NoticeSeconds = 0.35f;

    /// <summary>Seconds of hunting before it can give up.</summary>
    public const float HuntSeconds = 1f;

    /// <summary>Seconds of going away before it has given up.</summary>
    public const float AwaySeconds = 0.5f;

    /// <summary>Seconds without an attack before it has given up, or is calm again.</summary>
    public const float QuietSeconds = 2.5f;

    /// <summary>Seconds of the shake of one that gives up.</summary>
    public const float GiveUpSeconds = 0.7f;

    /// <summary>The share of health under which it is weary.</summary>
    public const float WearyShare = 0.3f;

    /// <summary>Seconds after a strike before a weary one looks weary again.</summary>
    public const float WearyReturnSeconds = 1f;

    /// <summary>How much faster a weary one breathes, on top of its own breath.</summary>
    public const float WearyBreath = 0.5f;

    private const float EaseSeconds = 0.2f;

    private bool _seen;
    private float _at;
    private float _calm;
    private float _hunted;
    private float _away;
    private float _sinceStrike;
    private float _noticedAt;
    private float _gaveUpAt;
    private bool _low;
    private float _lowShare;
    private float _wearyShare;
    private float _breathed;

    /// <summary>Gets what it shows this frame.</summary>
    /// <param name="seen">What is seen of it.</param>
    /// <param name="velocity">World units a second.</param>
    /// <param name="pace">The pace of its patrol.</param>
    /// <param name="animTime">Render clock in seconds.</param>
    public Feeling Step(in Sighting seen, Vector2 velocity, float pace, float animTime)
    {
        if (!_seen)
        {
            _seen = true;
            _at = animTime;
            _sinceStrike = QuietSeconds;
            _noticedAt = _gaveUpAt = float.NegativeInfinity;
        }

        float dt = Math.Clamp(animTime - _at, 0f, 0.1f);
        _at = animTime;
        float speed = velocity.Length();
        bool moving = ActorGait.IsDrawnWalking(velocity);
        bool runs = pace > 0f && speed > pace * Stride.RunStrideRatio;
        float heading = 0f;
        float distance = float.PositiveInfinity;
        if (seen.ToPlayer is { } to && moving)
        {
            distance = to.Length();
            heading = distance > 0f ? Vector2.Dot(velocity, to) / (speed * distance) : 0f;
        }

        bool towards = runs && heading > 0.5f;
        bool weak = !seen.Boss && seen.HealthShare > 0f && seen.HealthShare < WearyShare;
        _sinceStrike = seen.Striking ? 0f : _sinceStrike + dt;

        if (_calm >= CalmSeconds && (seen.Striking || (towards && distance <= NoticeWithin)))
        {
            _noticedAt = animTime;
        }

        _calm = !runs && _sinceStrike >= QuietSeconds ? _calm + dt : 0f;
        if (towards || seen.Striking)
        {
            _hunted += dt;
            _low = false;
        }
        else if (_calm >= QuietSeconds)
        {
            _hunted = 0f;
        }

        _away = moving && heading < -0.3f ? _away + dt : 0f;
        if (!weak && _hunted >= HuntSeconds && _away >= AwaySeconds && _sinceStrike >= QuietSeconds)
        {
            _gaveUpAt = animTime;
            _low = true;
            _hunted = 0f;
        }

        float sinceGaveUp = animTime - _gaveUpAt;
        _low &= moving || sinceGaveUp < GiveUpSeconds;
        _lowShare = Math.Clamp(_lowShare + ((_low ? dt : -dt) / EaseSeconds), 0f, 1f);

        bool weary = weak && _sinceStrike >= WearyReturnSeconds;
        _wearyShare = weak && !seen.Striking ? Math.Clamp(_wearyShare + ((weary ? dt : -dt) / EaseSeconds), 0f, 1f) : 0f;
        _breathed += dt * WearyBreath * _wearyShare;

        float notice = (animTime - _noticedAt) / NoticeSeconds;
        float giveUp = _low || _lowShare > 0f ? sinceGaveUp / GiveUpSeconds : -1f;
        return new Feeling(
            notice is >= 0f and < 1f ? notice : -1f,
            giveUp is >= 0f and < 1f ? giveUp : -1f,
            giveUp >= 1f ? _lowShare : 0f,
            _wearyShare,
            _breathed);
    }
}

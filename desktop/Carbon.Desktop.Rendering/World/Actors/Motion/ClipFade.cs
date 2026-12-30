// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.VectorArt.Animation;
using Carbon.Desktop.VectorArt.Animation.Compiled;
using Carbon.Desktop.VectorArt.Animation.Motion;

namespace Carbon.Desktop.Rendering.World.Actors.Motion;

/// <summary>
/// The clip a figure shows and the one it came from (ADR-063): a clip switch cross-fades from the previous pose over the
/// new clip's <see cref="CompiledVectorAnimation.BlendInSeconds"/>.
/// </summary>
internal struct ClipFade
{
    // A normalized clip that jumps back by more than this restarted (the next swing of a combo on the same clip).
    private const float RestartThreshold = 0.5f;

    private CompiledVectorAnimation? _clip;
    private float _time;
    private bool _isNormalized;
    private CompiledVectorAnimation? _fromClip;
    private float _fromTime;
    private bool _fromIsNormalized;
    private float _switchTime;
    private float _blendSeconds;
    private CompiledVectorAnimation? _before;

    /// <summary>Starts over with a clip that has nothing behind it.</summary>
    public void Start(CompiledVectorAnimation? clip, float time, bool isNormalized, float animTime)
    {
        _clip = clip;
        _time = time;
        _isNormalized = isNormalized;
        _fromClip = null;
        _before = null;
        _switchTime = animTime;
    }

    /// <summary>Records the clip shown this frame and returns the layer that fades the previous one out.</summary>
    public RigPoseLayers Show(CompiledVectorAnimation? clip, float time, bool isNormalized, float animTime)
    {
        bool restarted = isNormalized && _isNormalized && ReferenceEquals(_clip, clip) && time < _time - RestartThreshold;
        if (!ReferenceEquals(_clip, clip) || restarted)
        {
            _before = _clip;
            _fromClip = _clip;
            _fromTime = _time;
            _fromIsNormalized = _isNormalized;
            _switchTime = animTime;
            _blendSeconds = clip is null || IsInterruptedAttack(_clip, _time, _isNormalized) ? 0f : clip.BlendInSeconds;
            _clip = clip;
        }

        _time = time;
        _isNormalized = isNormalized;
        float weight = FromWeight(animTime - _switchTime, _blendSeconds);
        if (weight <= 0f || _fromClip is null)
        {
            _fromClip = null;
            return default;
        }

        return new RigPoseLayers
        {
            FromClip = _fromClip,
            FromTime = _fromTime,
            FromIsNormalized = _fromIsNormalized,
            FromWeight = weight,
        };
    }

    /// <summary>Gets the clip shown before the current one (none for a newly seen figure) and the seconds since the switch.</summary>
    public readonly (CompiledVectorAnimation? Before, float Since) Switched(float animTime) =>
        _clip is null ? (null, 0f) : (_before, animTime - _switchTime);

    /// <summary>
    /// Weight of the previous pose <paramref name="elapsed"/> seconds after a switch: 1 at the switch, eased to 0 at
    /// <paramref name="blendSeconds"/>; 0 when the switch does not blend.
    /// </summary>
    public static float FromWeight(float elapsed, float blendSeconds)
    {
        if (blendSeconds <= 0f || elapsed >= blendSeconds)
        {
            return 0f;
        }

        return 1f - KeyframeEasing.Apply(KeyframeEase.InOut, System.MathF.Max(0f, elapsed) / blendSeconds);
    }

    // An attack cut off before the end of its active window snaps to the next clip: the new swing's wind-up must start on
    // the server's beat, not under a fading strike.
    private static bool IsInterruptedAttack(CompiledVectorAnimation? clip, float time, bool isNormalized) =>
        clip is not null && !clip.Loop && isNormalized && time < clip.PhaseMarks.ActiveEnd;
}

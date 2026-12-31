// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.VectorArt.Animation;
using Carbon.Desktop.VectorArt.Animation.Compiled;
using Carbon.Desktop.VectorArt.Animation.Motion;

namespace Carbon.Desktop.Rendering.World.Actors.Motion;

/// <summary>
/// The springs of one figure's Cape and Tail bones (<see cref="SecondaryMotion"/>). They start at rest on the first sample,
/// so a newly seen figure does not swing. The wind pushes the cape through a spring of its own with the cape's stiffness,
/// kept in screen terms so that turning round does not swing it to the west.
/// </summary>
internal struct BodySprings
{
    private bool _started;
    private float _at;
    private SecondaryMotion.SpringState _cape;
    private SecondaryMotion.SpringState _tail;
    private SecondaryMotion.SpringState _blown;

    /// <summary>Steps the springs toward the lag for the forward speed.</summary>
    /// <param name="rig">The figure's rig.</param>
    /// <param name="forwardSpeed">Speed along the facing, world units per second.</param>
    /// <param name="animTime">Render clock in seconds.</param>
    /// <param name="blow">The wind's push on the cape toward the east, radians.</param>
    /// <param name="mirrored">Whether the figure is drawn mirrored, looking west.</param>
    /// <returns>The layers with only the Cape and Tail offsets set.</returns>
    public RigPoseLayers Step(CompiledVectorRig rig, float forwardSpeed, float animTime, float blow, bool mirrored)
    {
        SecondaryMotionConfig cape = rig.CapeSpring;
        SecondaryMotionConfig tail = rig.TailSpring;
        float capeTarget = SecondaryMotion.Target(in cape, forwardSpeed);
        float tailTarget = SecondaryMotion.Target(in tail, forwardSpeed);
        if (!_started)
        {
            _started = true;
            _at = animTime;
            _cape = new SecondaryMotion.SpringState { Angle = capeTarget };
            _tail = new SecondaryMotion.SpringState { Angle = tailTarget };
            _blown = new SecondaryMotion.SpringState { Angle = blow };
        }

        float dt = animTime - _at;
        _at = animTime;
        if (cape.IsEnabled)
        {
            SecondaryMotion.Step(ref _cape, in cape, capeTarget, dt);
            SecondaryMotion.Step(ref _blown, in cape, blow, dt);
        }

        if (tail.IsEnabled)
        {
            SecondaryMotion.Step(ref _tail, in tail, tailTarget, dt);
        }

        return new RigPoseLayers
        {
            // A positive turn swings a hem to the figure's left: east on screen only where the figure is mirrored.
            CapeRadians = cape.IsEnabled ? _cape.Angle + (mirrored ? _blown.Angle : -_blown.Angle) : 0f,
            TailRadians = tail.IsEnabled ? _tail.Angle : 0f,
        };
    }
}

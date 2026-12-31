// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Rendering.Common;
using Carbon.Desktop.Rendering.Common.LightingAndWeather;
using Carbon.Desktop.VectorArt.Animation;
using Carbon.Desktop.VectorArt.Animation.Compiled;
using Carbon.Desktop.VectorArt.Characters;
using Carbon.Desktop.VectorArt.Compiled;
using Carbon.Desktop.VectorArt.Rendering;
using Carbon.Graphics.Animation.Directions;

namespace Carbon.Desktop.Rendering.World.Boats;

/// <summary>
/// Decides how a boat lies under its sailor this frame: the view, the sway, the stroke or the sail and where the sailor
/// stands. <see cref="BoatPresenter"/> paints the result; the wake it leaves is remembered here for every sailor.
/// </summary>
internal sealed class BoatChoreography
{
    // One cell of the hull's motion, in world units.
    private const float Cell = 1.5f;

    private readonly BoatLog _log = new();
    private readonly BonePose[] _bones = new BonePose[(int)VectorBoneId.Count];

    /// <summary>Gets or sets the wind of the frame, which fills the sails.</summary>
    public WindField Wind { get; set; }

    /// <summary>Gets the wakes on the water.</summary>
    public BoatWake Wake { get; } = new();

    /// <summary>Resolves the boat and the sailor's place for this frame.</summary>
    /// <param name="sailor">The sailor.</param>
    /// <param name="feel">Motion options.</param>
    /// <param name="detailed">Whether the preset draws more than static shapes.</param>
    /// <param name="animTime">Render clock in seconds.</param>
    public BoatScene Prepare(in BoatSailor sailor, ImpactFeelOptions feel, bool detailed, float animTime)
    {
        BoatRecord record = _log.Note(sailor.Key, sailor.Boat, sailor.Velocity, animTime);
        bool still = feel.ReduceMotion;
        bool changing = BoatBoarding.Plays(record.ChangeAge, still);
        CompiledRideArt? boat = sailor.Boat ?? (changing && record.Leaving ? record.Boat : null);
        if (boat is null)
        {
            return new BoatScene(sailor.Key, null, _bones, RigView.Front, false, sailor.Foot, Vector2.UnitY, sailor.Foot, false, 0f, 0f, BoatBoarding.Aboard, animTime, still);
        }

        BoatBoarding boarding = changing ? BoatBoarding.Of(record.ChangeAge, record.Leaving, still) : BoatBoarding.Aboard;
        RigView view = RigPoser.ViewOf(sailor.Direction);
        bool mirrored = VectorRigRenderer.IsMirrored(sailor.Direction);
        bool moves = detailed && !still;
        float stroke = moves ? BoatStroke.Phase(record.Distance) : 0f;
        this.Pose(boat, view, stroke, record.Underway, sailor.Foot, animTime, detailed, still);

        float bob = 0f;
        float bow = 0f;
        float heel = 0f;
        if (moves)
        {
            bob = BoatSway.Bob(animTime, record.Underway) * Cell;
            bow = BoatSway.Bow(record.Underway, record.StartAge, record.StopAge) * Cell;
            heel = BoatSway.Heel(record.TurnAge, record.TurnSide) * Cell;
        }

        // Seen from the side the bow tips up about the middle of the hull and a turn shifts it; seen along its length the
        // whole hull lifts and a turn rolls it.
        float half = boat.Length * 0.5f;
        float sign = mirrored ? -1f : 1f;
        float tilt = view == RigView.Side ? -sign * MathF.Atan2(bow, half) : MathF.Atan2(heel, boat.Beam * 0.5f);
        float lift = view == RigView.Side ? heel : -bow * 0.5f;
        Vector2 hull = sailor.Foot + new Vector2(0f, bob + lift + ((1f - boarding.Rise) * 8f));
        for (int i = 0; i < _bones.Length; i++)
        {
            _bones[i].TiltRadians = tilt;
        }

        Vector2 seat = BoatSeat.Of(boat, sailor.Direction);
        (float sin, float cos) = MathF.SinCos(tilt);
        Vector2 aboard = hull + new Vector2((seat.X * cos) - (seat.Y * sin), (seat.X * sin) + (seat.Y * cos));
        bool carries = sailor.Boat is not null;
        float onBoard = carries ? boarding.Rise : 1f - boarding.Rise;
        Vector2 foot = Vector2.Lerp(sailor.Foot, aboard, carries ? onBoard : 1f - onBoard) - new Vector2(0f, boarding.Hop);

        Vector2 heading = sailor.Velocity.LengthSquared() > 100f ? Vector2.Normalize(sailor.Velocity) : sailor.Direction.ToVector();
        BoatScene scene = new(sailor.Key, boat, _bones, view, mirrored, hull, heading, foot, carries, stroke, record.Underway, boarding, animTime, still);
        if (detailed && carries && record.Underway > 0.5f)
        {
            this.Wake.Leave(sailor.Key, BoatShape.Stern(in scene), heading, boat.Beam, animTime);
        }

        return scene;
    }

    // The oars follow the stroke; the sail takes one of its pictures from speed and gust, and the pennant flies.
    private void Pose(CompiledRideArt boat, RigView view, float stroke, float underway, Vector2 position, float time, bool detailed, bool still)
    {
        CompiledVectorRig rig = boat.Behind;
        if (boat.Drive == RideDrive.Oars)
        {
            string clip = view switch
            {
                RigView.Side => "row_side",
                RigView.Back => "row_back",
                RigView.Front or _ => "row_front",
            };
            rig.EvaluatePose(clip, clip, stroke, isNormalized: true, _bones);
            return;
        }

        float gust = detailed && !still ? this.Wind.Gust(position) : 0.5f;
        float fill = detailed ? SailFill.Of(underway, gust) : SailFill.Half;
        rig.EvaluatePose("fill", "fill", fill, isNormalized: true, _bones);
        if (detailed && !still)
        {
            _bones[(int)VectorBoneId.Tail].Dy += MathF.Round(MathF.Sin(time * 9f)) * 0.7f;
        }
    }
}

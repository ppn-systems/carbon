// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Contracts.Adventures.Fishing;
using Carbon.Desktop.Rendering.Feedback;
using Carbon.Graphics.Animation.Directions;

namespace Carbon.Desktop.Rendering.World.Fishing;

/// <summary>One fisher's cast, resolved for one frame: everything a painter needs and nothing about whose it is.</summary>
/// <param name="Beat">The moment of its story.</param>
/// <param name="Water">The point of the water the float was thrown at.</param>
/// <param name="Facing">The way the fisher turns.</param>
/// <param name="ItemId">The fish of a catch.</param>
/// <param name="Time">Render clock of the frame.</param>
/// <param name="Feel">Motion and flash options.</param>
/// <param name="Slipping">In one's own contest, whether the fish is off the zone.</param>
/// <param name="Size">The size of the fish of a catch.</param>
internal readonly record struct CastScene(
    CastBeat Beat, Vector2 Water, Direction8 Facing, uint ItemId, float Time, ImpactFeelOptions Feel, bool Slipping = false,
    FishSize Size = FishSize.None)
{
    /// <summary>Gets whether anything of the cast shows.</summary>
    public bool Shows => this.Beat.Moment != CastMoment.None;

    /// <summary>Gets whether motion is reduced.</summary>
    public bool Still => this.Feel.ReduceMotion;

    /// <summary>
    /// Gets whether the cast holds its fisher's body: not once it is over and they walk, when the walk has it again while
    /// line and float play out.
    /// </summary>
    public bool Poses(bool walking) => this.Shows
        && !(walking && this.Beat.Moment is CastMoment.Lift or CastMoment.Hold or CastMoment.Empty or CastMoment.Snap or CastMoment.CalledOff);
}

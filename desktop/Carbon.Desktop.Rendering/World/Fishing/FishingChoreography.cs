// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Contracts.Items;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Rendering.Feedback;
using Carbon.Desktop.VectorArt.Characters;
using Carbon.Desktop.VectorArt.Rendering;
using Carbon.Graphics.Animation.Directions;
using Carbon.Items.Definitions;

namespace Carbon.Desktop.Rendering.World.Fishing;

/// <summary>Decides what of a cast shows this frame and how its fisher stands. <see cref="FishingPresenter"/> paints it.</summary>
internal sealed class FishingChoreography
{
    private readonly FishingLog _log = new();

    /// <summary>
    /// Gets whether a rod is in a fisher's hand: one stands, on their own feet, holding an item that can fish. How the art
    /// carries it is the art's matter.
    /// </summary>
    public static bool HoldsRod(ItemArchetype? held, bool downed, bool riding, bool aboard) =>
        !downed && !riding && !aboard && held is not null && (held.Capabilities & ToolCapabilities.Fishing) != 0;

    /// <summary>Resolves the cast for this frame.</summary>
    /// <param name="view">What the server says.</param>
    /// <param name="fisher">The fisher's position.</param>
    /// <param name="tileSize">World units of a tile.</param>
    /// <param name="hasRod">Whether a rod is in the fisher's hand.</param>
    /// <param name="feel">Motion options.</param>
    /// <param name="time">Render clock in seconds.</param>
    public FishingScene Prepare(in FishingView view, Vector2 fisher, float tileSize, bool hasRod, ImpactFeelOptions feel, float time)
    {
        FishingMoment moment = _log.Note(in view, time);
        bool still = feel.ReduceMotion;
        bool out_ = view.IsActive;
        float leap = moment.Phase == FishingPhase.Caught && moment.Age < FishingFloat.CatchSeconds ? moment.Age / FishingFloat.CatchSeconds : -1f;
        float reel = moment.Phase is FishingPhase.Missed or FishingPhase.Cancelled && moment.Age < FishingFloat.ReelSeconds
            ? moment.Age / FishingFloat.ReelSeconds
            : -1f;
        if (!hasRod || (!out_ && leap < 0f && reel < 0f))
        {
            return default;
        }

        Vector2 water = new((moment.TileX + 0.5f) * tileSize, (moment.TileY + 0.5f) * tileSize);
        Direction8 facing = DirectionExtensions.FromVector(water - fisher, Direction8.South);
        RigView view_ = RigPoser.ViewOf(facing);
        bool bite = moment.Phase == FishingPhase.Bite;
        float flight = !out_ || still || moment.OutAge >= FishingFloat.FlightSeconds ? 1f : moment.OutAge / FishingFloat.FlightSeconds;
        int under = bite
            ? (still ? 3 : FishingFloat.Dip(moment.Age))
            : still || flight < 1f ? 0 : FishingFloat.Bob(time);
        float angle = FishingRodAim.Of(view_, VectorRigRenderer.IsMirrored(facing), out_ ? moment.OutAge : -1f, bite, leap >= 0f, still);
        string clip = view_ == RigView.Side ? FishingScene.HoldSideClip : FishingScene.HoldClip;
        return new FishingScene(true, clip, facing, angle, water, flight, reel, leap, bite, under, moment.Age, moment.ItemId, time, still);
    }
}

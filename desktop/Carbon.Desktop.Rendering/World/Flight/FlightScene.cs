// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Rendering.Cells;
using Carbon.Desktop.Rendering.World.Flight.Backdrop;
using Carbon.Desktop.Rendering.World.Flight.Balloon;
using Carbon.Desktop.Rendering.World.Flight.Moments;
using Carbon.Desktop.Rendering.World.Sky;

namespace Carbon.Desktop.Rendering.World.Flight;

/// <summary>Composes one frame of a flight from the back to the front; it holds nothing but the still paintings.</summary>
internal sealed class FlightScene
{
    // Rows from the balloon's middle down to the foot of its basket.
    private const int MiddleToFoot = 45;

    private readonly IFlightPainting _sky = new SkyPainting();
    private readonly IFlightPainting _farShore = new FarShorePainting();
    private readonly IFlightPainting _river = new RiverForestPainting();
    private readonly IFlightPainting _village = new VillagePainting();
    private readonly IFlightPainting _island = new FloatingIslandPainting();
    private readonly CellVeil _veil = new();
    private readonly FlightBankPainter _banks = new();

    public void Compose(IFlightStage stage, in FlightView view, in FlightMoment moment, bool ascending, in FlightSettings settings, float time)
    {
        ArgumentNullException.ThrowIfNull(stage);
        bool birds = !settings.Low && !settings.ReduceMotion && (view.Palette == SkyPalette.Day || view.Palette == SkyPalette.Twilight);
        float travel = moment.Travel;

        stage.Still(_sky, StillBox.At(in view, 0));
        if (view.Palette == SkyPalette.Night)
        {
            FlightTwinkles.Paint(stage.Cells, in view, time, beating: !settings.ReduceMotion && !settings.Low);
        }

        if (!settings.Low)
        {
            _banks.Paint(stage.Cells, in view, FlightBankLayer.Far, FlightBankLayer.Far, travel, ascending);
            DistantIslandPainter.Paint(stage.Cells, in view, travel, ascending);
        }

        // On the low preset the two nearer layers move as one.
        FlightBankLayer nearPace = settings.Low ? FlightBankLayer.Middle : FlightBankLayer.Near;

        this.Land(stage, in view, in moment, settings.Low);
        _banks.Paint(stage.Cells, in view, FlightBankLayer.Middle, FlightBankLayer.Middle, travel, ascending);

        // The island hangs nearer than the passing clouds, so none of them covers its roofs.
        this.Island(stage, in view, in moment, ascending);
        if (birds)
        {
            FlockPainter.Paint(stage.Cells, in view, travel, time, ascending);
        }

        if (view.Palette != SkyPalette.Rain && !settings.Low && !settings.ReduceMotion)
        {
            WindPainter.Paint(stage.Cells, in view, travel, ascending);
        }

        Balloon(stage, in view, in moment, ascending, in settings, time);
        _banks.Paint(stage.Cells, in view, FlightBankLayer.Near, nearPace, travel, ascending);
        if (view.Palette == SkyPalette.Rain)
        {
            RainSteps.Paint(stage.Cells, in view, settings.ReduceMotion ? 0f : time);
        }

        this.Bank(stage, in view, in moment);

        (int from, int to) = CloudSweep.Film(view.Rows, moment.End.Sweep, ascending);
        stage.Show(from, to, moment.End.FilmAlpha);
        CloudSweep.Paint(stage.Cover, in view, moment.End.Sweep, ascending);
    }

    // A fading bank is painted once a cell first: its overlapping halves and clusters would show through one another.
    private void Bank(IFlightStage stage, in FlightView view, in FlightMoment moment)
    {
        if (moment.Bank.Alpha >= 1f)
        {
            CloudBank.Paint(stage.Cells, in view, moment.Bank.Part);
            return;
        }

        _veil.Clear(view.Columns, view.Rows);
        CloudBank.Paint(_veil, in view, moment.Bank.Part);
        _veil.Lay(stage.Cells, moment.Bank.Alpha);
    }

    private void Land(IFlightStage stage, in FlightView view, in FlightMoment moment, bool low)
    {
        LandMoment land = moment.Land;
        stage.Still(_farShore, LandPlacement.Place(in view, in land, LandDepth.Far, low));
        stage.Still(_river, LandPlacement.Place(in view, in land, LandDepth.Middle, low));
        stage.Still(_village, LandPlacement.Place(in view, in land, LandDepth.Near, low));
    }

    private void Island(IFlightStage stage, in FlightView view, in FlightMoment moment, bool ascending)
    {
        // Asked for from the first frame, while it still hangs above the window, so it is painted behind the bank.
        if (ascending)
        {
            stage.Still(_island, StillBox.At(in view, -(int)MathF.Round((1f - moment.Land.IslandDrop) * view.Rows * 0.66f)));
        }
    }

    private static void Balloon(IFlightStage stage, in FlightView view, in FlightMoment moment, bool ascending, in FlightSettings settings, float time)
    {
        int x = (view.Columns / 2) + moment.Vessel.Sway;
        int foot = (int)MathF.Round(moment.Vessel.Height * view.Rows) + MiddleToFoot + moment.Vessel.Dip;
        bool burning = BurnerRhythm.Burns(time, ascending, settings.ReduceFlashes);
        BalloonPose pose = new(
            moment.Vessel.Lean, burning, settings.ReduceMotion ? 0 : (int)(time * 9f) % 3, view.LampsLit, moment.Vessel.Trail, FlightHeading.Stream(ascending));

        BalloonPainter.PaintBack(stage.Cells, x, foot, in pose);
        stage.Flame(x, foot + BalloonShape.BurnerRow, time, burning, settings.ReduceMotion);
        stage.Passenger(x, foot, time, FlightHeading.Look(ascending), burning);
        BalloonPainter.PaintFront(stage.Cells, x, foot, in pose);
    }
}

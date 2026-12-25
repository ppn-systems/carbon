// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Rendering.Cells;
using Carbon.Desktop.Rendering.World.Sky;

namespace Carbon.Desktop.Rendering.World.Flight;

/// <summary>Composes one frame of a flight from the back to the front; it holds nothing but the still paintings.</summary>
internal sealed class FlightScene
{
    // Rows from the balloon's middle down to the foot of its basket.
    private const int MiddleToFoot = 41;

    private readonly IFlightPainting _sky = new SkyPainting();
    private readonly IFlightPainting _farShore = new FarShorePainting();
    private readonly IFlightPainting _river = new RiverForestPainting();
    private readonly IFlightPainting _village = new VillagePainting();
    private readonly IFlightPainting _island = new FloatingIslandPainting();
    private readonly CellVeil _veil = new();

    public void Compose(IFlightStage stage, in FlightView view, in FlightMoment moment, bool ascending, in FlightSettings settings, float time)
    {
        ArgumentNullException.ThrowIfNull(stage);
        bool birds = !settings.Low && (view.Palette == SkyPalette.Day || view.Palette == SkyPalette.Twilight);
        float clouds = moment.Travel;

        stage.Still(_sky, 0);
        if (!settings.Low)
        {
            FlightClouds.Paint(stage.Cells, in view, CloudDepth.Far, clouds, ascending);
        }

        this.Land(stage, in view, in moment, settings.Low);
        FlightClouds.Paint(stage.Cells, in view, CloudDepth.Middle, clouds, ascending);

        // The island hangs nearer than the passing clouds, so none of them covers its roofs.
        this.Island(stage, in view, in moment, ascending);
        if (birds)
        {
            BirdFlock.Paint(stage.Cells, in view, clouds);
        }

        Balloon(stage, in view, in moment, ascending, in settings, time);
        FlightClouds.Paint(stage.Cells, in view, CloudDepth.Near, clouds, ascending);
        if (view.Palette == SkyPalette.Rain)
        {
            RainSteps.Paint(stage.Cells, in view, clouds);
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

    // The farther a layer lies, the less it moves; on the low preset all move as one.
    private void Land(IFlightStage stage, in FlightView view, in FlightMoment moment, bool low)
    {
        float away = (1f - moment.Land.Rise) * view.Rows;
        stage.Still(_farShore, (int)MathF.Round(away * (low ? 0.36f : 0.26f)));
        stage.Still(_river, (int)MathF.Round(away * (low ? 0.36f : 0.34f)));
        stage.Still(_village, (int)MathF.Round(away * (low ? 0.36f : 0.44f)));
    }

    private void Island(IFlightStage stage, in FlightView view, in FlightMoment moment, bool ascending)
    {
        // Asked for from the first frame, while it still hangs above the window, so it is painted behind the bank.
        if (ascending)
        {
            stage.Still(_island, -(int)MathF.Round((1f - moment.Land.IslandDrop) * view.Rows * 0.66f));
        }
    }

    private static void Balloon(IFlightStage stage, in FlightView view, in FlightMoment moment, bool ascending, in FlightSettings settings, float time)
    {
        int x = (view.Columns / 2) + moment.Vessel.Sway;
        int foot = (int)MathF.Round(moment.Vessel.Height * view.Rows) + MiddleToFoot + moment.Vessel.Dip;
        bool burning = BurnerRhythm.Burns(time, ascending, settings.ReduceFlashes);
        BalloonPose pose = new(moment.Vessel.Lean, burning, settings.ReduceMotion ? 0 : (int)(time * 9f) % 3, view.LampsLit);

        BalloonPainter.PaintBack(stage.Cells, x, foot, in pose);
        stage.Flame(x, foot + BalloonShape.BurnerRow, time, burning, settings.ReduceMotion);
        stage.Passenger(x, foot, time);
        BalloonPainter.PaintFront(stage.Cells, x, foot, in pose);
    }
}

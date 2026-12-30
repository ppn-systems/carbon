// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Desktop.Rendering.Cells;
using Carbon.Desktop.Rendering.World.Flight.Balloon;
using Carbon.Desktop.Rendering.World.Flight.Moments;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.OpenGL.Abstractions;
using Carbon.Graphics.OpenGL.Textures;

namespace Carbon.Desktop.Rendering.World.Flight;

/// <summary>
/// A frame of a flight on the GPU: still pictures painted once, the moving parts painted into a frame of one pixel a cell,
/// which is blown up to the window, and the closing clouds over it.
/// </summary>
internal sealed class FlightStage : IFlightStage, IDisposable
{
    private readonly CellSurfaces _cells;
    private readonly GeometryCellCanvas _cover;
    private readonly FlightPassenger _passenger;
    private readonly FlightStillLedger _ledger = new();
    private readonly Dictionary<IFlightPainting, RenderTarget2D> _stills = [];
    private FlightView _view;
    private int _width;
    private int _height;
    private bool _open;
    private bool _shown;

    public FlightStage(IGraphicsDevice device, FlightPassenger passenger)
    {
        _passenger = passenger ?? throw new ArgumentNullException(nameof(passenger));
        _cells = new CellSurfaces(device ?? throw new ArgumentNullException(nameof(device)));
        _cover = new GeometryCellCanvas(_cells.Painter);
    }

    /// <inheritdoc/>
    public ICellCanvas Cells
    {
        get
        {
            this.OpenFilm();
            return _cells.Canvas;
        }
    }

    /// <inheritdoc/>
    public ICellCanvas Cover
    {
        get
        {
            if (!_open)
            {
                _cover.CellSize = _view.Grid.Cell;
                _cells.Painter.Begin(Matrix4x4.CreateOrthographicOffCenter(0f, _width, _height, 0f, -1f, 1f));
                _open = true;
            }

            return _cover;
        }
    }

    /// <summary>Starts a frame for a window of <paramref name="width"/> by <paramref name="height"/> pixels.</summary>
    public void BeginFrame(in FlightView view, int width, int height)
    {
        if (view != _view)
        {
            this.ReleasePictures();
            _view = view;
        }

        (_width, _height, _shown) = (width, height, false);
        _ledger.BeginFrame();
        _cells.BeginFrame(view.Grid);
    }

    /// <summary>Ends the frame: whatever is still open is drawn and the window is painted on again.</summary>
    public void EndFrame()
    {
        this.Close();
        if (!_shown)
        {
            this.Show(0, _view.Rows, 1f);
        }
    }

    /// <inheritdoc/>
    public void Still(IFlightPainting painting, in StillBox box)
    {
        this.Close();
        if (!_ledger.IsPainted(painting))
        {
            if (!_ledger.TryPaint(painting))
            {
                return;
            }

            this.Paint(painting);
        }

        _cells.Compose(_view.Grid, _stills[painting], new RectangleF(box.X, box.Y, box.Width, box.Height), ColorRgba.White);
    }

    /// <inheritdoc/>
    public void Flame(int x, int row, float time, bool burning, bool still)
    {
        this.OpenFilm();
        BurnerFlame.Draw(_cells.Painter, new Vector2(x + 0.5f, row), 1f, time, burning, still);
    }

    /// <inheritdoc/>
    public void Passenger(int x, int row, float time, int look, bool burning)
    {
        this.OpenFilm();
        _passenger.Draw(_cells.Painter, x, row, time, look, burning);
    }

    /// <inheritdoc/>
    public void Show(int fromRow, int toRow, float opacity)
    {
        this.Close();
        _shown = true;
        _cells.Present(_view.Grid, _width, _height, fromRow, toRow, opacity);
    }

    /// <summary>Frees every picture; the next flight paints its own.</summary>
    public void ReleasePictures()
    {
        foreach (RenderTarget2D picture in _stills.Values)
        {
            picture.Dispose();
        }

        _stills.Clear();
        _ledger.Forget();
        _cells.ReleaseFrame();
        _view = default;
    }

    public void Dispose()
    {
        this.ReleasePictures();
        _cells.Dispose();
    }

    private void Paint(IFlightPainting painting)
    {
        CellGrid grid = _view.Grid;
        RenderTarget2D picture = _cells.Create(grid.LayerColumns, grid.Rows);
        _stills[painting] = picture;
        _cells.Begin(picture);
        Matrix4x4 margin = Matrix4x4.CreateTranslation(CellGrid.Margin, 0f, 0f);
        _cells.Painter.Begin(CellSurfaces.Projection(grid.LayerColumns, grid.Rows, margin), CellSurfaces.PaintBlend);
        painting.Paint(_cells.Canvas, in _view);
        _cells.Painter.End();

        // Back to the frame, keeping what it already holds.
        _cells.ResumeFrame();
    }

    private void OpenFilm()
    {
        if (!_open)
        {
            _cells.Painter.Begin(CellSurfaces.Projection(_view.Columns, _view.Rows, Matrix4x4.Identity), CellSurfaces.PaintBlend);
            _open = true;
        }
    }

    private void Close()
    {
        if (_open)
        {
            _cells.Painter.End();
            _open = false;
        }
    }
}

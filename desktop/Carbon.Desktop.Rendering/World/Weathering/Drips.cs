// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Rendering.Common;
using Carbon.Desktop.Rendering.Common.LightingAndWeather;
using Carbon.Desktop.Rendering.World.Terrain.Roofs;
using Carbon.Desktop.Rendering.World.Terrain.Roofs.Geometry;
using Carbon.Desktop.Rendering.World.Terrain.Roofs.Painters;
using Carbon.Desktop.Rendering.World.Weathering.Trails;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Maps.Props;
using Carbon.Maps.Streaming;

namespace Carbon.Desktop.Rendering.World.Weathering;

/// <summary>
/// The drips of the view: from the front eave of a house one place in 1.5 tiles, from a crown one place, at most
/// <see cref="Most"/>. Places are gathered each frame and drawn by <see cref="DripTimetable"/>. Allocation-free.
/// </summary>
internal sealed class Drips
{
    public const int Most = 24;

    private const float Cell = PuddleSpot.Cell;
    private const float EaveSpacing = 48f;
    private const float InFront = 3f;

    private static readonly ColorRgba s_drop = new(0xD6, 0xE8, 0xF8, 220);

    private readonly DripPlace[] _places = new DripPlace[Most];

    // Crowns are met while they are drawn, before the eaves are asked: they wait here for the places the eaves leave.
    private readonly DripPlace[] _crowns = new DripPlace[Most];
    private int _crownCount;
    private RectangleF _view;
    private float _sinceRain = float.PositiveInfinity;

    public int Count { get; private set; }

    public DripPlace PlaceAt(int i) => _places[i];

    /// <summary>Starts a frame: the view drips are wanted in and how long ago it rained.</summary>
    public void Begin(in RectangleF view, float sinceRain)
    {
        this.Count = 0;
        _crownCount = 0;
        _view = view;
        _sinceRain = sinceRain;
    }

    /// <summary>Adds the eaves of the houses that stand in <paramref name="view"/> and are not faded for the hero.</summary>
    public void AddEaves(Houses houses, float tileSize, in RectangleF view)
    {
        ArgumentNullException.ThrowIfNull(houses);
        for (int room = 0; room < houses.InView.RoomCount && this.Count < Most; room++)
        {
            int building = houses.InView.BuildingOf(room);
            if (houses.InView.IsSnowed(building) || houses.Opacity.Of(building) < 0.99f)
            {
                continue;
            }

            RoofRoom info = houses.InView.Room(room);
            if (info.IsRectangular)
            {
                RectangleF roof = houses.Area.RectOf(in info);
                this.AddEave(info.MinX * tileSize, (info.MaxX + 1) * tileSize, roof.Y + roof.Height, houses.Area.FootLineOf(in info), in view);
                continue;
            }

            ReadOnlySpan<RoofRun> runs = houses.Area.RunsOf(room);
            for (int i = 0; i < runs.Length; i++)
            {
                for (int column = runs[i].X0; column < runs[i].X1;)
                {
                    RoofSpan span = RoofSpans.At(runs, in runs[i], column);
                    if ((span.Open & SnowEdge.Bottom) != 0)
                    {
                        RectangleF roof = houses.Area.RectOf(in runs[i]);
                        this.AddEave(span.From * tileSize, span.To * tileSize, roof.Y + roof.Height, houses.Area.FootLineOf(in runs[i]), in view);
                    }

                    column = span.To;
                }
            }
        }
    }

    /// <summary>
    /// Keeps the one place of a crown, if it is in view and has not run dry; none in a snow land, where a crown holds snow.
    /// </summary>
    /// <param name="world">The land the tree stands on.</param>
    /// <param name="tree">The tree.</param>
    /// <param name="crown">The box its crown is drawn in.</param>
    public void AddCrown(ChunkWorld2D world, in MapProp tree, in RectangleF crown)
    {
        ArgumentNullException.ThrowIfNull(world);
        float ground = tree.WorldPositionY + (12f * tree.Scale);
        uint seed = WeatherHash.Of((int)crown.X, (int)ground, 31u);
        float x = crown.X + (crown.Width * (0.2f + (0.6f * (((seed >> 8) & 0xFF) / 255f))));
        float from = crown.Y + (crown.Height * 0.85f);
        if (_crownCount >= Most || !(_sinceRain < DripTimetable.CrownSeconds) || from >= ground
            || x < _view.X || x > _view.X + _view.Width || ground < _view.Y || from > _view.Y + _view.Height)
        {
            return;
        }

        bool snowed = SnowLand.Is(world.Ground.PeekTile(
            (int)MathF.Floor(tree.WorldPositionX / world.TileSize), (int)MathF.Floor(tree.WorldPositionY / world.TileSize)).Biome);
        if (!snowed)
        {
            _crowns[_crownCount++] = new DripPlace(x, from, ground, DripTimetable.CrownSeconds, seed);
        }
    }

    /// <summary>Gives the crowns the places the eaves have left.</summary>
    public void TakeCrowns()
    {
        for (int i = 0; i < _crownCount && this.Count < Most; i++)
        {
            _places[this.Count++] = _crowns[i];
        }

        _crownCount = 0;
    }

    public void Draw(
        GeometryBatch batch, ChunkWorld2D world, PuddleLayer puddles, float sinceRain, float time)
    {
        ArgumentNullException.ThrowIfNull(batch);
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(puddles);
        for (int i = 0; i < this.Count; i++)
        {
            ref readonly DripPlace place = ref _places[i];
            if (!DripTimetable.TryGetDrop(time, place.Seed, sinceRain, place.DriesIn, out float age))
            {
                continue;
            }

            if (age < DripTimetable.FallSeconds)
            {
                float fallen = age / DripTimetable.FallSeconds;
                Vector2 at = WildPixels.Snap(new Vector2(place.X, float.Lerp(place.From, place.To, fallen * fallen)), Cell);
                batch.FillRectangle(new RectangleF(at.X, at.Y - (2f * Cell), Cell, 2f * Cell), s_drop);
            }
            else
            {
                float spent = (age - DripTimetable.FallSeconds) / DripTimetable.SplashSeconds;
                DropLanding.Draw(batch, world, puddles, new Vector2(place.X, place.To), Cell, spent, spent);
            }
        }
    }

    private void AddEave(float left, float right, float eave, float ground, in RectangleF view)
    {
        if (ground < view.Y || eave > view.Y + view.Height)
        {
            return;
        }

        for (float x = left + (EaveSpacing * 0.5f); x < right && this.Count < Most; x += EaveSpacing)
        {
            if (x >= view.X && x <= view.X + view.Width)
            {
                uint seed = WeatherHash.Of((int)x, (int)ground, 32u);
                _places[this.Count++] = new DripPlace(x + ((seed % 9u) - 4f), eave, ground + InFront, DripTimetable.EaveSeconds, seed);
            }
        }
    }
}

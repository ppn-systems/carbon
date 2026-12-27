// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Maps.Data;

namespace Carbon.Desktop.Rendering.World.Terrain.Roofs;

/// <summary>Builds the parts that know and draw the houses of one world; a caller asks the part it needs.</summary>
internal sealed class Houses
{
    /// <param name="tileSize">Tile edge in world pixels.</param>
    /// <param name="ground">The terrain the houses stand on.</param>
    public Houses(float tileSize, ITileSource ground)
    {
        IrregularRoofLayout roofs = new(tileSize);
        this.InView = new HousesInView(tileSize);
        this.Shelf = new HouseShelf();
        this.Fronts = new HouseFrontLayout(tileSize, this.Shelf);
        this.Survey = new HouseSurvey(tileSize, this.InView, new RoomFinder(), new BuildingGrouper(ground), this.Fronts, roofs, this.Shelf);
        this.Place = new PlayerPlace(this.InView, tileSize);
        this.Area = new RoofArea(tileSize, this.InView, roofs);
        this.Opacity = new RoofOpacity(this.InView, this.Place, this.Area);
        this.Renderer = new RoofRenderer(
            tileSize,
            this.InView,
            roofs,
            this.Area,
            this.Opacity,
            new FacadeRenderer(tileSize, this.Fronts),
            new HouseShadowPainter(tileSize, this.Fronts),
            new RectRoofPainter(tileSize, this.Area, new SideEntrancePainter(tileSize), this.Shelf),
            new RunsRoofPainter(tileSize, roofs, this.Area, new RunsDeckPainter(tileSize, this.Area, this.Shelf)));
        this.Cover = new RoofCover(tileSize, this.InView, this.Area, this.Opacity);
        this.Mask = new ExteriorMaskPainter(tileSize, this.InView, this.Place);
        this.Lights = new HouseLights(tileSize, this.InView, this.Fronts, this.Opacity);
    }

    public HousesInView InView { get; }

    /// <summary>Gets the things there are for a house to keep; the art in use is put up there.</summary>
    public HouseShelf Shelf { get; }

    public HouseFrontLayout Fronts { get; }

    public HouseSurvey Survey { get; }

    public PlayerPlace Place { get; }

    public RoofArea Area { get; }

    public RoofOpacity Opacity { get; }

    public RoofRenderer Renderer { get; }

    public RoofCover Cover { get; }

    public ExteriorMaskPainter Mask { get; }

    public HouseLights Lights { get; }
}

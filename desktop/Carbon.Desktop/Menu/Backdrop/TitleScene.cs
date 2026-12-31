// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Desktop.Menu.Backdrop.Camp;
using Carbon.Desktop.Menu.Backdrop.Scenery;

namespace Carbon.Desktop.Menu.Backdrop;

/// <summary>
/// The title scene from back to front: a camp on a lake shore at night. Still paintings and moving parts, each with the
/// depth it moves at as the pointer crosses the window.
/// </summary>
internal static class TitleScene
{
    public static IReadOnlyList<SceneLayer> Layers { get; } =
    [
        SceneLayer.Still(0, new SkyPainter(dusk: false)),
        SceneLayer.Still(0, new SkyPainter(dusk: true), SceneLayerKind.DuskStill),
        SceneLayer.Still(0, new StarSky()),
        SceneLayer.Moving(0, new StarTwinkle()),
        SceneLayer.Moving(0, new ShootingStar()),
        SceneLayer.Still(1, new MoonPainter()),
        SceneLayer.Moving(1, new CloudDrift()),
        SceneLayer.Still(1, MountainRange.Far),
        SceneLayer.Still(2, MountainRange.Near),
        SceneLayer.Still(2, PineRow.Far),
        SceneLayer.Moving(2, new MistBands()),
        SceneLayer.Still(2, PineRow.Near),
        SceneLayer.Still(2, new LakeReflections()),
        SceneLayer.Moving(2, new WaterMotion()),
        SceneLayer.Still(4, new ShorePainter()),
        SceneLayer.Still(4, new CottagePainter()),
        SceneLayer.Still(4, new LanternPostPainter()),
        SceneLayer.Moving(4, new FirePool(), SceneLayerKind.Light),
        new(4, SceneLayerKind.Scenery, null, null),
        SceneLayer.Moving(4, new ChimneySmoke()),
        new(4, SceneLayerKind.Figures, null, null),
        SceneLayer.Moving(4, new FireGlow(), SceneLayerKind.Light),
        SceneLayer.Moving(4, new FireSparks()),
        SceneLayer.Moving(7, new Fireflies(), SceneLayerKind.Alive),
        SceneLayer.Moving(7, new FrontGrass()),
    ];
}

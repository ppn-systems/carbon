// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.App.Rendering.Cells;

namespace Carbon.App.Rendering.World.Ruins;

/// <summary>
/// A broken wall of a ruin below, for the codex: on the ground the walls are baked in code, and no picture file shows one.
/// High in the west with a round shoulder, stepping down to the east, with the one band through it.
/// </summary>
internal static class BrokenWallPainter
{
    private const int Width = 30;
    private const int Height = 36;
    private const int AnchorX = 13;
    private const int Foot = 33;

    public static RuinPicture Compose()
    {
        CellSketch<RuinInk> s = new(Width, Height, RuinInk.Edge);
        RuinMasonry.Stone(s, new(2, 33), new(2, 8), new(5, 4), new(10, 5), new(11, 11), new(16, 12), new(17, 18), new(22, 19), new(23, 33));
        RuinMasonry.Courses(s, 2, 23, 33, [27, 12], block: 10);
        RuinMasonry.Band(s, 2, 23, Foot);
        s.Seal();
        RuinMasonry.Growth(s, 3, 32, 4, 11);
        s.Settle();
        RuinMasonry.Fallen(s, 21, 34, 6, 5, tip: 1);
        return RuinPicture.Of(s.Cells(mirrored: false), Width, AnchorX, Foot);
    }
}

// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Rendering.World.Farming;

/// <summary>
/// The drawings of the six crops (ADR-103): a seed mound, a sprout, a young plant, a grown one with flower or unripe fruit
/// and the ripe plant. Each is written as it looks, without the outline (<see cref="CropCompiler"/>).
/// </summary>
internal static class CropDrawings
{
    // Nothing of a seed mound lies above this row, so it neither grows nor leans.
    private const int NoHinge = -100;

    public static CropSketch WheatMound { get; } = Mound('w');

    public static CropSketch WheatSprout { get; } = new(
        -2,
        [
            "..l..",
            "l.g.l",
            "g.g.g",
            ".ggd.",
            "..d..",
        ]);

    public static CropSketch WheatYoung { get; } = new(
        -1,
        [
            "...l...",
            ".l.g..l",
            ".g.g.lg",
            "lg.g.g.",
            ".dg.gd.",
            "..gdg..",
            "...d...",
        ], Rise: 2);

    public static CropSketch WheatGrown { get; } = new(
        -3,
        [
            ".......l.",
            "....l..gl",
            ".l..gl.lg",
            ".gl.lg.gd",
            ".lg.gd.g.",
            ".gd.g..g.",
            "..g.g.g..",
            ".l.ggg...",
            "..lgdgl..",
        ]);

    public static CropSketch WheatRipe { get; } = new(
        -4,
        [
            ".....w..w",
            "..w.wy.wy",
            "..y.yw.yw",
            ".wy.wy.wy",
            ".yw.yw.yw",
            ".wy.ys.s.",
            ".ys.s..s.",
            "..s.s.s..",
            "..s.s.s..",
            ".sssssg..",
        ]);

    public static CropSketch CarrotMound { get; } = Mound('o');

    public static CropSketch CarrotSprout { get; } = new(
        -2,
        [
            "l...l",
            "gl.lg",
            ".glg.",
            "..d..",
        ]);

    public static CropSketch CarrotYoung { get; } = new(
        -1,
        [
            "...l...",
            "l..l..l",
            "gl.g.lg",
            ".gl.lg.",
            "l.gdg.l",
            ".ggdgg.",
            "...d...",
        ], Rise: 2);

    public static CropSketch CarrotGrown { get; } = new(
        -2,
        [
            "...WWW...",
            ".W.WnW.W.",
            "..WWdWW..",
            "l..gdg..l",
            ".gl.g.lg.",
            "l.gldlg.l",
            ".ggdgdgg.",
            "...gdg...",
            "...poo...",
        ]);

    public static CropSketch CarrotRipe { get; } = new(
        -3,
        [
            "....l....",
            "l...l...l",
            "gl..g..lg",
            ".gl.g.lg.",
            "l.gldlg.l",
            ".ggdgdgg.",
            "...ppo...",
            "..ppoor..",
            "...oor...",
            "..zzrzz..",
        ]);

    public static CropSketch PotatoMound { get; } = Mound('u');

    public static CropSketch PotatoSprout { get; } = new(
        -2,
        [
            ".ll....",
            "lggd.l.",
            ".gd.lgg",
            "..d..d.",
        ]);

    public static CropSketch PotatoYoung { get; } = new(
        -1,
        [
            ".l...l.",
            "llg.lgg",
            ".gglggd",
            "llggddd",
            "..gdg..",
            "...d...",
        ], Rise: 2);

    public static CropSketch PotatoGrown { get; } = new(
        -2,
        [
            ".b.....b.",
            "bnb.l.bnb",
            ".gllbllg.",
            "llgbnbggd",
            "lggggggdd",
            "lggdggdgd",
            ".ggd.ddd.",
            "....d....",
            "..zzdzz..",
        ]);

    public static CropSketch PotatoRipe { get; } = new(
        -5,
        [
            "..lllgg..",
            ".llgggggd",
            "llggdggdd",
            ".ggddgdd.",
            ".uu.d.uu.",
            "uttq.uttq",
            ".qq#uu#qq",
            "zzzuttqzz",
            "zzzzqqzzz",
        ]);

    public static CropSketch TomatoMound { get; } = Mound('R');

    public static CropSketch TomatoSprout { get; } = new(
        -2,
        [
            "...ll",
            "..gl.",
            "llg..",
            ".dg..",
            "..d..",
        ]);

    public static CropSketch TomatoYoung { get; } = new(
        -1,
        [
            "...k...",
            ".llkl..",
            "llgkgg.",
            ".ggkggd",
            "llgkgdd",
            "..dkd..",
            "...k...",
        ], Rise: 2);

    public static CropSketch TomatoGrown { get; } = new(
        -2,
        [
            "....k....",
            "..llklg..",
            ".lnggkggg",
            "llggkgndd",
            ".gdlggdg.",
            "lgdydgdyd",
            ".gggdkdd.",
            "....k....",
            "....k....",
        ]);

    public static CropSketch TomatoRipe { get; } = new(
        -4,
        [
            "....k....",
            "....k....",
            ".llgkgg..",
            "lTRdgTRg.",
            "gRDdlRDgd",
            "lddgldddd",
            ".gdTRdgd.",
            "..dRDddd.",
            "....k....",
            "....k....",
        ]);

    public static CropSketch PumpkinMound { get; } = Mound('L');

    public static CropSketch PumpkinSprout { get; } = new(
        -1,
        [
            "ll...ll",
            "lggd.gg",
            ".ggdgd.",
            "...d...",
        ]);

    public static CropSketch PumpkinYoung { get; } = new(
        -1,
        [
            "....ll...",
            ".ll.lggg.",
            "lggggggdd",
            "lggdlggd.",
            "..ddgdd..",
            "...dgd...",
        ], Rise: 2);

    public static CropSketch PumpkinGrown { get; } = new(
        -2,
        [
            "..ll.....",
            ".lgggll..",
            "lggdggggl",
            "lggdglggd",
            "gnggllgdd",
            "nnnggggdd",
            "gngdlgddd",
            ".ll.d..d.",
            ".dd.mPm..",
        ]);

    public static CropSketch PumpkinRipe { get; } = new(
        -5,
        [
            "....kk...",
            "...dk.ll.",
            "...PkPgl.",
            ".LLPmPPP.",
            "LLPPmPPPm",
            "LPPmPPPmm",
            "PPPmPPPmm",
            ".PPmPPmm.",
            "..mmmmm..",
        ]);

    public static CropSketch MoonflowerMound { get; } = Mound('e');

    public static CropSketch MoonflowerSprout { get; } = new(
        -2,
        [
            "..a..",
            ".ga..",
            "lg...",
            ".d...",
            ".d...",
        ]);

    public static CropSketch MoonflowerYoung { get; } = new(
        -1,
        [
            "...a...",
            "..aea..",
            "...g...",
            "ll.g...",
            ".lgg.ll",
            "...ggg.",
            "...d...",
        ], Rise: 2);

    public static CropSketch MoonflowerGrown { get; } = new(
        -1,
        [
            "....e....",
            "...eea...",
            "..aeeaa..",
            "..gaaag..",
            "...gdg...",
            "ll..g..ll",
            ".lggg.lg.",
            "....gdg..",
            "....d....",
        ]);

    public static CropSketch MoonflowerRipe { get; } = new(
        -3,
        [
            "....e....",
            ".e.eWe.e.",
            ".eeWWWee.",
            "eWWnnnWWe",
            ".eWnnnWa.",
            ".aaWWWaa.",
            "aa.aga.aa",
            "ll..g..ll",
            ".llgggll.",
            "....d....",
        ]);

    // A rounded heap of earth with a furrow in its shaded side and one seed of the crop.
    private static CropSketch Mound(char seed) => new(
        NoHinge,
        [
            ".ZZZ.",
            $"ZZ{seed}zz",
        ]);
}

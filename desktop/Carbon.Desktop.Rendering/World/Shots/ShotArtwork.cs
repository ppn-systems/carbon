// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Rendering.World.Shots.Shapes;

namespace Carbon.Desktop.Rendering.World.Shots;

/// <summary>
/// The drawings of the shots in art pixels, each facing east and south-east; <see cref="ShotSprite"/> turns them to the other
/// six ways. <c>r m c</c> are the rim, middle and core of the element, <c>w</c> wood, <c>s</c> the head, <c>b</c> bone,
/// <c>f</c> the fletching, <c>p</c> other pale strands and <c>o</c> a dark core; <c>.</c> is empty.
/// </summary>
internal static class ShotArtwork
{
    /// <summary>The arrow, facing east and south-east: a barbed head wider than the two vanes swept back behind it.</summary>
    public static readonly ShotDrawing Arrow = new(
        [
            "........s....",
            "ff......sss..",
            "..wwwwwwsssss",
            "ff......sss..",
            "........s....",
        ],
        [
            "..f......",
            "..f......",
            "ffww.....",
            "...ww....",
            "....ww...s",
            ".....ww..s",
            "........ss",
            "......ssss",
            ".....sssss",
        ]);

    /// <summary>The bone arrow, facing east and south-east: the same flight, a barbed point of bone with a dark core.</summary>
    public static readonly ShotDrawing BoneArrow = new(
        [
            "......bb.....",
            "ff.....bbbb..",
            "..wwwwwbobbbb",
            "ff.....bbbb..",
            "......bb.....",
        ],
        [
            "..f.......",
            "..f.......",
            "ffww......",
            "...ww...b.",
            "....ww..b.",
            ".....wb.bb",
            ".......bob",
            "......bbbb",
            "....bbbbbb",
        ]);

    /// <summary>The bolt, facing east and south-east.</summary>
    public static readonly ShotDrawing Bolt = new(
        [
            ".......wwwws..",
            ".....pwwwwwsss",
            "....p..wwwws..",
            "...p..........",
            ".mm...........",
            "mccm..........",
            ".mm...........",
        ],
        [
            ".mm..........",
            "mccm.........",
            ".mm.p........",
            ".....p.......",
            "......pww....",
            "......wwww...",
            ".......wwww..",
            "........wwws.",
            ".........wsss",
            "..........sss",
        ]);

    /// <summary>The drop, facing east and south-east.</summary>
    public static readonly ShotDrawing Drop = new(
        [
            ".......rmmm..",
            ".....rmmmmmm.",
            "r..rmmmmmccmm",
            ".....rmmmmcm.",
            ".......rmmm..",
        ],
        [
            "r...........",
            "............",
            "..r.........",
            "...rr.......",
            "...rmmr.....",
            "....mmmmm...",
            "....rmmmmm..",
            ".....mmmccm.",
            "......mmccm.",
            ".......mmm..",
        ]);

    /// <summary>The orb, facing east and south-east.</summary>
    public static readonly ShotDrawing Orb = new(
        [
            "..rrr..",
            ".rmmmr.",
            "rmmcmmr",
            "rmcccmr",
            "rmmcmmr",
            ".rmmmr.",
            "..rrr..",
        ],
        [
            "..rrr..",
            ".rmmmr.",
            "rmmcmmr",
            "rmcccmr",
            "rmmcmmr",
            ".rmmmr.",
            "..rrr..",
        ]);

    /// <summary>The orb in its second frame, facing east and south-east.</summary>
    public static readonly ShotDrawing OrbPulse = new(
        [
            "..rrr..",
            ".rmmmr.",
            "rmmmmmr",
            "rmmcmmr",
            "rmmmmmr",
            ".rmmmr.",
            "..rrr..",
        ],
        [
            "..rrr..",
            ".rmmmr.",
            "rmmmmmr",
            "rmmcmmr",
            "rmmmmmr",
            ".rmmmr.",
            "..rrr..",
        ]);

    /// <summary>The flames, facing east and south-east.</summary>
    public static readonly ShotDrawing Flames = new(
        [
            "..r..rrr..",
            "....rmmmr.",
            ".r.rmmccmr",
            "rrmmmcccmr",
            "..rrmmccmr",
            ".r..rmmmr.",
            "......rrr.",
        ],
        [
            ".r.........",
            "..r..r.....",
            "r...rr.....",
            ".r.rrmrrr..",
            "...rmmmmmr.",
            "..rrmmccmmr",
            "....mmcccmr",
            "....rmmccmr",
            "....rmmmmr.",
            ".....rrrr..",
        ]);

    /// <summary>The flames in its second frame, facing east and south-east.</summary>
    public static readonly ShotDrawing FlamesFlicker = new(
        [
            ".....rrr..",
            ".r..rmmmr.",
            "..rrmmccmr",
            ".rmmmcccmr",
            "r.rrmmccmr",
            "....rmmmr.",
            "..r...rrr.",
        ],
        [
            "...........",
            "r..r.r.....",
            ".r..r......",
            "..rrrmrrr..",
            ".r.rmmmmmr.",
            "...rmmccmmr",
            "..r.mmcccmr",
            "....rmmccmr",
            "....rmmmmr.",
            ".....rrrr..",
        ]);

    /// <summary>The thread, facing east and south-east.</summary>
    public static readonly ShotDrawing Thread = new(
        [
            "p...rrr..",
            ".p.rmpmr.",
            "..ppmmpmr",
            ".prmpcmmr",
            "..rmmpcpr",
            "...rpmmr.",
            "....rrr..",
        ],
        [
            "p...rrr..",
            ".p.rmpmr.",
            "..ppmmpmr",
            ".prmpcmmr",
            "..rmmpcpr",
            "...rpmmr.",
            "....rrr..",
        ]);

    /// <summary>The pollen, facing east and south-east.</summary>
    public static readonly ShotDrawing Pollen = new(
        [
            ".m...r.",
            "rcm.m..",
            ".m.mcm.",
            ".r..m.r",
            "...mcm.",
            ".r..m..",
        ],
        [
            ".m...r.",
            "rcm.m..",
            ".m.mcm.",
            ".r..m.r",
            "...mcm.",
            ".r..m..",
        ]);

    /// <summary>The pollen in its second frame, facing east and south-east.</summary>
    public static readonly ShotDrawing PollenDrift = new(
        [
            "..m....",
            ".r.mcm.",
            "mcm.m..",
            ".m...r.",
            "r..mcm.",
            "....m.r",
        ],
        [
            "..m....",
            ".r.mcm.",
            "mcm.m..",
            ".m...r.",
            "r..mcm.",
            "....m.r",
        ]);

    /// <summary>The feather, facing east and south-east.</summary>
    public static readonly ShotDrawing Feather = new(
        [
            "......rrmm....",
            "..r.rrmmmmmm..",
            "cccccccccccccc",
            "..r.rrmmmmmm..",
            "......rrmm....",
        ],
        [
            "r............",
            ".c...........",
            "..c..........",
            "...cr........",
            "...mcm.......",
            "....mcm......",
            ".....mcmm....",
            "......mcmm...",
            ".......mcmm..",
            "........mcmm.",
            ".........mcc.",
            "..........cc.",
        ]);

    /// <summary>The curl, facing east and south-east.</summary>
    public static readonly ShotDrawing Curl = new(
        [
            "rr.....",
            ".rmm...",
            "..rmmm.",
            "...mcmm",
            "...mccm",
            "...mcmm",
            "..rmmm.",
            ".rmm...",
            "rr.....",
        ],
        [
            "........rr",
            ".......rm.",
            "......rm..",
            ".....rmm..",
            "r...rmcm..",
            ".mrrmccm..",
            "..mmccmm..",
            "....mmm...",
        ]);

    /// <summary>The curl in its second frame, facing east and south-east.</summary>
    public static readonly ShotDrawing CurlSpray = new(
        [
            "r......",
            ".rrm...",
            "..rmmm.",
            "r..mcmm",
            "...mccm",
            "r..mcmm",
            "..rmmm.",
            ".rrm...",
            "r......",
        ],
        [
            ".......r..",
            "........m.",
            "......rm..",
            ".....rmm..",
            ".r..rmcm..",
            "..rrmccm..",
            "...mccmm..",
            ".....mmm..",
        ]);

    /// <summary>The crest, facing east and south-east.</summary>
    public static readonly ShotDrawing Crest = new(
        [
            "rm.....",
            ".rmm...",
            "..rmmc.",
            "...rmmc",
            "...rmcm",
            "...rmmc",
            "..rmmc.",
            ".rmm...",
            "rm.....",
        ],
        [
            "........mr",
            ".......mr.",
            "......mmr.",
            ".....mmc..",
            "m...rmmc..",
            "rmmrmcm...",
            ".rmmmcm...",
            "..rrmm....",
        ]);

    /// <summary>The crest in its second frame, facing east and south-east.</summary>
    public static readonly ShotDrawing CrestFoam = new(
        [
            ".m.....",
            ".rmc...",
            "r.rmmm.",
            "...rmcc",
            "...rmmm",
            "...rmcc",
            "r.rmmm.",
            ".rmc...",
            ".m.....",
        ],
        [
            "..........",
            ".......mr.",
            "......mcr.",
            ".....mmm..",
            ".m..rmcm..",
            ".mmrmmm...",
            "..rmcmm...",
            "...rrm....",
        ]);

    /// <summary>The splinter, facing east and south-east.</summary>
    public static readonly ShotDrawing Splinter = new(
        [
            "...........rr......",
            "......rrrmmmmmr....",
            "..rrrmmmmmccccccmm.",
            "rrmmmmmcccccccccccc",
            "..rrmmmmmmmmccccmm.",
            ".....rrrmmmmmmmr...",
            "..........rrr......",
        ],
        [
            "rr..............",
            ".rm.............",
            ".rmm............",
            "..rmm.r.........",
            "..rmmmmmr.......",
            "...rmmcmmr......",
            "....rmccmmr.....",
            "...rrmmccmmr....",
            "......rmccmmr...",
            ".......rmcccmr..",
            "........rmcccmm.",
            ".........rmcccm.",
            "..........rmccc.",
            "............mcc.",
        ]);

    /// <summary>The thorn, facing east and south-east.</summary>
    public static readonly ShotDrawing Thorn = new(
        [
            "..r.....r............",
            "...rr....rr..........",
            "..rrmmmmmmmmmm.......",
            "rrmmmmmmmmmmmmmmmcccc",
            "..rrmmmmmmmmmm.......",
            "...rr....rr..........",
            "..r.....r............",
        ],
        [
            "rr.............",
            ".rm............",
            "..rmm..........",
            "...mmmmr.......",
            "....mmmm.......",
            "....r.mmmm.....",
            ".......mmmm....",
            "........mmmm...",
            ".........mmc...",
            "..........mcc..",
            "...........ccc.",
            "............cc.",
            "..............c",
        ]);

    /// <summary>The bigfeather, facing east and south-east.</summary>
    public static readonly ShotDrawing GreatFeather = new(
        [
            "........rrmmm.......",
            "....r.rrmmmmmmmm....",
            "..rr.rrmmmmmmmmmmm..",
            "cccccccccccccccccccc",
            "..rr.rrmmmmmmmmmmm..",
            "....r.rrmmmmmmmm....",
            "........rrmmm.......",
        ],
        [
            "r..............",
            ".c.............",
            "..c.r..........",
            "r..c.r.........",
            ".rr.crm........",
            "..rrmcmm.......",
            "...rmmcmmm.....",
            "....rmmcmmm....",
            ".....rmmcmmm...",
            "......mmmcmmm..",
            ".......mmmcmm..",
            "........mmmcmm.",
            ".........mmmcc.",
            "..........mmcc.",
            "...........ccc.",
        ]);

    /// <summary>The bigdrop, facing east and south-east.</summary>
    public static readonly ShotDrawing GreatDrop = new(
        [
            "..........rmmmm....",
            "........rmmmmmmmm..",
            ".r....rmmmmmmcccmm.",
            "rr..rrmmmmmmccccmm.",
            ".r....rmmmmmmmccmm.",
            "r.......rmmmmmmmm..",
            "..........rmmmm....",
        ],
        [
            ".r.............",
            "r.r............",
            ".r.r...........",
            "....rr.........",
            "....rmmr.......",
            ".....mmmm......",
            ".....rmmmmmm...",
            ".....mmmmmmmm..",
            "......mmmmcccm.",
            "......mmmmccccm",
            ".......mmmmcccm",
            "........mmmmcm.",
            ".........mmmm..",
        ]);

    /// <summary>The bigflames, facing east and south-east.</summary>
    public static readonly ShotDrawing Fireball = new(
        [
            "...r....rrrr...",
            ".......rmmmmr..",
            ".r..r.rmmccccr.",
            "..rrrmmmcccccmr",
            "rrrmmmmmcccccmr",
            "..rrrmmmmccccr.",
            ".r..r.rmmmmmr..",
            "...r....rrrr...",
        ],
        [
            "r..............",
            ".r....r........",
            "..r....r.......",
            "r..rr.rr.......",
            "....rrrrrrrr...",
            "..r.rmmmmmmmr..",
            ".....rmmmmmmmr.",
            "....rrmmcccmmmr",
            ".....rmmcccccmr",
            ".....rmmccccccr",
            ".....rmmcccccr.",
            "......rmmccmmr.",
            ".......rrmmrr..",
            ".........rr....",
        ]);

    /// <summary>The bigflames in its second frame, facing east and south-east.</summary>
    public static readonly ShotDrawing FireballFlicker = new(
        [
            ".......rrrr....",
            "..r...rmmmmr...",
            "....r.rmmccccr.",
            ".rrrrmmmcccccmr",
            "..rrmmmmcccccmr",
            ".rrrrmmmmccccr.",
            "....r.rmmmmmr..",
            "..r....rrrr....",
        ],
        [
            "..r............",
            "r......r.......",
            "....r..........",
            ".r..r.rr.......",
            "...rrrrrrrrr...",
            ".r..rmmmmmmmr..",
            "....rrmmmmmmmr.",
            ".....rmmcccmmmr",
            "....rrmmcccccmr",
            ".....rmmccccccr",
            ".....rmmcccccr.",
            "......rmmccmmr.",
            ".......rrmmrr..",
            ".........rr....",
        ]);
}

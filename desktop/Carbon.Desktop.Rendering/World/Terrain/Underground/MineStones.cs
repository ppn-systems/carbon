// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Graphics.Batching.Common;
using Carbon.Maps.Caverns.Kinds;

namespace Carbon.Desktop.Rendering.World.Terrain.Underground;

/// <summary>The stone of each kind of mine: the floor of its caves and the rock of its walls (ADR-194 D4).</summary>
internal static class MineStones
{
    // How far cut stone leans to the rock of its mine.
    private const float CutShade = 0.65f;

    private static readonly FloorStyle s_stoneFloor = new(
        new(0x3B, 0x42, 0x52), new(0x36, 0x3C, 0x4C), new(0x29, 0x2E, 0x3C), new(0x56, 0x5F, 0x72), new(0x2A, 0x2F, 0x3D));

    private static readonly FloorStyle s_frostFloor = new(
        new(0x4E, 0x6A, 0x8C), new(0x47, 0x62, 0x83), new(0x34, 0x4A, 0x68), new(0x8C, 0xB2, 0xD8), new(0x37, 0x4E, 0x6E));

    private static readonly FloorStyle s_sandFloor = new(
        new(0x72, 0x57, 0x3C), new(0x6A, 0x50, 0x37), new(0x51, 0x3C, 0x2A), new(0x9E, 0x7C, 0x56), new(0x55, 0x3F, 0x2C));

    private static readonly FloorStyle s_bogFloor = new(
        new(0x31, 0x45, 0x36), new(0x2C, 0x3E, 0x31), new(0x1D, 0x2B, 0x22), new(0x50, 0x70, 0x4E), new(0x21, 0x31, 0x27));

    private static readonly FloorStyle s_emberFloor = new(
        new(0x46, 0x2F, 0x32), new(0x3F, 0x2A, 0x2E), new(0x27, 0x16, 0x1A), new(0x72, 0x48, 0x44), new(0x2F, 0x1D, 0x21));

    private static readonly WallStyle s_stoneWall = new(
        false, new(0x95, 0x9E, 0xC2), new(0x6C, 0x74, 0x98), new(0x4C, 0x53, 0x72), new(0x42, 0x48, 0x66),
        new(0x60, 0x68, 0x8A), new(0x2A, 0x2D, 0x44), new(0x1B, 0x1C, 0x2E));

    private static readonly WallStyle s_frostWall = new(
        false, new(0xE2, 0xF4, 0xFF), new(0xA4, 0xCC, 0xEA), new(0x60, 0x88, 0xB6), new(0x52, 0x78, 0xA6),
        new(0x90, 0xBC, 0xE4), new(0x2C, 0x44, 0x68), new(0x1A, 0x2A, 0x48));

    private static readonly WallStyle s_sandWall = new(
        false, new(0xF0, 0xCA, 0x8C), new(0xC0, 0x92, 0x60), new(0x94, 0x6A, 0x46), new(0x83, 0x5C, 0x3C),
        new(0xB8, 0x8C, 0x5E), new(0x4E, 0x33, 0x22), new(0x33, 0x20, 0x17));

    private static readonly WallStyle s_bogWall = new(
        false, new(0x94, 0xBA, 0x76), new(0x62, 0x86, 0x55), new(0x42, 0x5E, 0x47), new(0x38, 0x50, 0x3F),
        new(0x5A, 0x7C, 0x58), new(0x1B, 0x2C, 0x23), new(0x10, 0x1B, 0x16));

    private static readonly WallStyle s_emberWall = new(
        false, new(0xC4, 0x80, 0x6A), new(0x8C, 0x52, 0x4A), new(0x58, 0x36, 0x3C), new(0x4B, 0x2D, 0x34),
        new(0x7C, 0x4C, 0x4A), new(0x2C, 0x12, 0x15), new(0x19, 0x0A, 0x0D));

    /// <summary>Gets the floor of the caves of a kind.</summary>
    public static FloorStyle Floor(MineKind mine) => mine switch
    {
        MineKind.Frost => s_frostFloor,
        MineKind.Sand => s_sandFloor,
        MineKind.Bog => s_bogFloor,
        MineKind.Ember => s_emberFloor,
        MineKind.Stone or _ => s_stoneFloor,
    };

    /// <summary>Gets the rough rock of the walls of a kind.</summary>
    public static WallStyle Wall(MineKind mine) => mine switch
    {
        MineKind.Frost => s_frostWall,
        MineKind.Sand => s_sandWall,
        MineKind.Bog => s_bogWall,
        MineKind.Ember => s_emberWall,
        MineKind.Stone or _ => s_stoneWall,
    };

    /// <summary>Gets a cut floor shaded toward the floor of its mine; a stone mine leaves it as it is.</summary>
    public static FloorStyle Tint(FloorStyle cut, MineKind mine)
    {
        if (mine == MineKind.Stone)
        {
            return cut;
        }

        FloorStyle rock = Floor(mine);
        return new FloorStyle(
            Mix(cut.Tone, rock.Tone), Mix(cut.ToneOther, rock.ToneOther), Mix(cut.Joint, rock.Joint), Mix(cut.Lit, rock.Lit),
            Mix(cut.Dark, rock.Dark));
    }

    /// <summary>Gets a cut wall shaded toward the rock of its mine; a stone mine leaves it as it is.</summary>
    public static WallStyle Tint(WallStyle cut, MineKind mine)
    {
        if (mine == MineKind.Stone)
        {
            return cut;
        }

        WallStyle rock = Wall(mine);
        return new WallStyle(
            cut.Cut, Mix(cut.Crest, rock.Crest), Mix(cut.CrestShade, rock.CrestShade), Mix(cut.Block, rock.Block),
            Mix(cut.BlockDeep, rock.BlockDeep), Mix(cut.BlockLit, rock.BlockLit), Mix(cut.Seam, rock.Seam), Mix(cut.Foot, rock.Foot));
    }

    private static ColorRgba Mix(ColorRgba from, ColorRgba to) => new(
        Mix(from.R, to.R), Mix(from.G, to.G), Mix(from.B, to.B), from.A);

    private static byte Mix(byte from, byte to) => (byte)(from + ((to - from) * CutShade));
}

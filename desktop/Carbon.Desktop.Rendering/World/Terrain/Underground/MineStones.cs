// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Rendering.World.Underground;
using Carbon.Graphics.Batching.Common;
using Carbon.Maps.Caverns.Kinds;

namespace Carbon.Desktop.Rendering.World.Terrain.Underground;

/// <summary>Cut stone, shaded toward the rock of the mine it was cut in (ADR-194 D4).</summary>
internal static class MineStones
{
    // How far cut stone leans to the rock of its mine.
    private const float CutShade = 0.65f;

    /// <summary>Gets a cut floor shaded toward the floor of its mine; a stone mine leaves it as it is.</summary>
    public static FloorStyle Tint(FloorStyle cut, MineKind mine)
    {
        if (mine == MineKind.Stone)
        {
            return cut;
        }

        FloorStyle rock = MineLooks.Of(mine).Floor;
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

        WallStyle rock = MineLooks.Of(mine).Wall;
        return new WallStyle(
            cut.Cut, Mix(cut.Crest, rock.Crest), Mix(cut.CrestShade, rock.CrestShade), Mix(cut.Block, rock.Block),
            Mix(cut.BlockDeep, rock.BlockDeep), Mix(cut.BlockLit, rock.BlockLit), Mix(cut.Seam, rock.Seam), Mix(cut.Foot, rock.Foot));
    }

    private static ColorRgba Mix(ColorRgba from, ColorRgba to) => new(
        Mix(from.R, to.R), Mix(from.G, to.G), Mix(from.B, to.B), from.A);

    private static byte Mix(byte from, byte to) => (byte)(from + ((to - from) * CutShade));
}

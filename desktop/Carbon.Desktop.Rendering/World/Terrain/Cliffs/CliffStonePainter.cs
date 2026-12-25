// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.Rendering.Atmospherics;
using Carbon.Desktop.Rendering.World.Terrain.Shores;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Procedural;

namespace Carbon.Desktop.Rendering.World.Terrain.Cliffs;

/// <summary>A stone with its shadow below and left and its lit top: at the foot of cliffs and on rock shores.</summary>
internal static class CliffStonePainter
{
    private static readonly ColorRgba s_dropShade = SunShadow.Shade(80);

    /// <summary>A fallen stone at the foot of a cliff.</summary>
    public static void Fallen(ChunkMeshBuilder builder, float x, float y, in CliffRock rock)
    {
        builder.AddRectangle(new RectangleF(x - 1f, y + 1f, 6f, 3f), s_dropShade);
        builder.AddRectangle(new RectangleF(x, y, 4f, 3f), rock.Base);
        builder.AddRectangle(new RectangleF(x, y, 3f, 1f), rock.Lit);
    }

    /// <summary>A stone of a shore, in art pixels, lit from the upper left.</summary>
    public static void Stone(in ShoreBrush brush, Vector2 at, int width, int height, in CliffRock rock)
    {
        brush.Fill(at, 1, 1, width, height, s_dropShade);
        brush.Fill(at, 1, 0, width - 2, 1, rock.Lit);
        brush.Fill(at, 0, 1, width, height - 1, rock.Base);
        brush.Fill(at, 0, 1, 1, height - 2, rock.Lit);
        brush.Fill(at, width - 1, 2, 1, height - 2, rock.Seam);
        brush.Fill(at, 1, height - 1, width - 1, 1, rock.Seam);
    }
}

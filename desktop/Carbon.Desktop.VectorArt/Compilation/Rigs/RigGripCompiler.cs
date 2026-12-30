// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.VectorArt.Dtos.Rigs;

namespace Carbon.Desktop.VectorArt.Compilation.Rigs;

/// <summary>Compiles the <c>weaponGrip</c> of a rig; a side without one takes the south grip.</summary>
internal static class RigGripCompiler
{
    public static RigGrips Compile(CvgEntityRigDto dto)
    {
        Vector2 south = CvgGeometryParser.ResolveGrip(dto.WeaponGrip, "south", new Vector2(8f, -10f));
        return new RigGrips(
            south,
            CvgGeometryParser.ResolveGrip(dto.WeaponGrip, "side", south),
            CvgGeometryParser.ResolveGrip(dto.WeaponGrip, "north", new Vector2(8f, -14f)));
    }
}

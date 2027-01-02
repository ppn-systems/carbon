// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Maps.Caverns.Kinds;
using Carbon.Maps.Data;
using Carbon.Maps.Props;
using Carbon.Primitives.Hashing;
using Carbon.Primitives.Random;

namespace Carbon.Maps.Caverns;

/// <summary>Lays the braziers and the ore of a pocket: veins thick in the alcoves and along the walls (ADR-076, ADR-194).</summary>
internal sealed class CavernOrePlacer(ulong seed, MineOreTable ores)
{
    private const float SpireShare = 0.22f;

    /// <summary>Places a brazier or a vein on a tile, when the tile takes one.</summary>
    public bool TryPlace(in CavernSpot spot, CavernFloor floor, float roll, in CavernStance stance, ref DeterministicRandom rng, List<CavernPropEntry> props)
    {
        // Soul-fire braziers framing the inner rim of the great hall and the grottoes.
        if (spot.IsHallOrGrotto &&
            (spot.WorldX & 3) == 0 && (spot.WorldY & 3) == 0 &&
            floor.HasFloorMargin(spot.LocalX, spot.LocalY, margin: 1) &&
            !floor.HasFloorMargin(spot.LocalX, spot.LocalY, margin: 3) &&
            roll < 0.24f)
        {
            props.Add(stance.Put(in spot, MapPropKind.SoulBrazier, isSolid: true));
            return true;
        }

        if ((spot.WorldX & 1) != 0 || (spot.WorldY & 1) != 0)
        {
            return false;
        }

        bool isAlcove = spot.Chamber == CavernChamberKind.OreAlcove;
        if (roll >= (isAlcove ? 0.23f : spot.NearWall ? 0.17f : 0.075f))
        {
            return false;
        }

        float mineral = rng.NextFloat(0f, 1f);
        bool alongWall = spot.NearWall && !isAlcove;
        if (alongWall && mineral < SpireShare)
        {
            props.Add(stance.Put(in spot, MapPropKind.StalagmiteSpire, isSolid: true));
            return true;
        }

        // The rest of the roll is stretched over the whole table, so that a wall does not shift the shares of the ores.
        float pick = alongWall ? (mineral - SpireShare) / (1f - SpireShare) : mineral;
        bool starfall = BiomePropResolver.IsStarfallBand(spot.WorldX, spot.WorldY) &&
            SpatialHash.Hash32(seed, spot.WorldX, spot.WorldY, 0x57A2UL) % 10 == 0;
        CavernPropEntry vein = stance.Put(in spot, starfall ? MapPropKind.StarfallVein : ores.Pick(pick), isSolid: true);
        if (vein.Prop.Type == MapPropKind.GreatRock)
        {
            vein = vein with { Prop = vein.Prop with { Destructibility = GreatRockHardness.Of(ores.MinTier) } };
        }

        props.Add(vein);
        return true;
    }
}

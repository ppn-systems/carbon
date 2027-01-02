// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Maps.Data;

namespace Carbon.Maps.Caverns;

/// <summary>The colours and size a prop of a cavern is made with.</summary>
internal readonly record struct CavernPropLook(uint Primary, uint Secondary, float Radius)
{
    public static CavernPropLook Of(MapPropKind kind) => kind switch
    {
        MapPropKind.CopperVein => new(0x78350FFF, 0x2DD4BFFF, 21f),
        MapPropKind.IronVein => new(0x334155FF, 0xEA580CFF, 21f),
        MapPropKind.CoalDeposit => new(0x18181BFF, 0x3F3F46FF, 21f),
        MapPropKind.SilverVein => new(0x475569FF, 0xF1F5F9FF, 21f),
        MapPropKind.GoldVein => new(0x1E293BFF, 0xFACC15FF, 21f),
        MapPropKind.CrystalCluster => new(0x7E22CEFF, 0xC084FCFF, 23f),
        MapPropKind.GlacialCrystal => new(0x0EA5E9FF, 0xE0F2FEFF, 22f),
        MapPropKind.BasaltPillar => new(0x09090BFF, 0x27272AFF, 23f),
        MapPropKind.EmberiteVein => new(0x1C1917FF, 0xF97316FF, 21f),
        MapPropKind.StarfallVein => new(0x2E1065FF, 0xC4B5FDFF, 21f),
        MapPropKind.StalagmiteSpire => new(0x475569FF, 0xF43F5EFF, 18f),
        MapPropKind.BonePile => new(0xE2E8F0FF, 0x34D399FF, 13f),
        MapPropKind.CobwebCluster => new(0xCBD5E1FF, 0x64748BFF, 14f),
        MapPropKind.SoulBrazier => new(0x2DD4BFFF, 0x1E293BFF, 15f),
        MapPropKind.MushroomCluster => new(0x0EA5E9FF, 0xE0F2FEFF, 13f),
        MapPropKind.LooseStones => new(0x64748BFF, 0x334155FF, 12f),
        MapPropKind.IcicleCluster => new(0x7DD3FCFF, 0xE0F2FEFF, 14f),
        MapPropKind.FrozenBones => new(0xE2E8F0FF, 0x93C5FDFF, 14f),
        MapPropKind.BuriedPillar => new(0xD6B07AFF, 0x8A6A45FF, 16f),
        MapPropKind.SandDrift => new(0xD9B173FF, 0xB08A55FF, 16f),
        MapPropKind.CaveRoots => new(0x7A5A3AFF, 0x4A3624FF, 15f),
        MapPropKind.GlowCaps => new(0x5EEAD4FF, 0xCCFBF1FF, 13f),
        MapPropKind.EmberCrack => new(0xF97316FF, 0x1C1917FF, 15f),
        MapPropKind.BasaltShards => new(0x27272AFF, 0x52525BFF, 15f),
        MapPropKind.FloorSpikeTrap => new(0x94A3B8FF, 0x334155FF, 11f),
        MapPropKind.ToxicSporeVent => new(0x84CC16FF, 0x365314FF, 11f),
        MapPropKind.FrostRimeTrap => new(0xBAE6FDFF, 0x38BDF8FF, 11f),
        MapPropKind.SandBladeTrap => new(0xCBD5E1FF, 0x92703FFF, 11f),
        MapPropKind.EmberVent => new(0xEF4444FF, 0x431407FF, 11f),
        MapPropKind.Motherlode => new(0x475569FF, 0xFACC15FF, 40f),
        MapPropKind.GiantGlowcap => new(0x1D8A8CFF, 0x35B3ACFF, 24f),
        MapPropKind.MossyBoulder => new(0x1D8A8CFF, 0x35B3ACFF, 22f),
        MapPropKind.SporePods => new(0x1D8A8CFF, 0x35B3ACFF, 18f),
        MapPropKind.DripstoneCluster => new(0x1D8A8CFF, 0x35B3ACFF, 20f),
        MapPropKind.GlowcapBed => new(0x1D8A8CFF, 0x35B3ACFF, 22f),
        MapPropKind.DrownedPillar => new(0x4B5260FF, 0x2E333FFF, 26f),
        MapPropKind.LightReeds => new(0x5E8C80FF, 0x33524FFF, 14f),
        MapPropKind.WaveWornRock => new(0x4B5260FF, 0x2E333FFF, 22f),
        MapPropKind.ShellHeap => new(0xD9C6B2FF, 0x9C8577FF, 20f),
        MapPropKind.PearlClam => new(0x6F6488FF, 0x463C5EFF, 20f),
        MapPropKind.CrystalSpire => new(0x8B5CE6FF, 0xC3A8FAFF, 26f),
        MapPropKind.CrystalFan => new(0x8B5CE6FF, 0xC3A8FAFF, 20f),
        MapPropKind.GeodeBoulder => new(0x8B5CE6FF, 0xC3A8FAFF, 22f),
        MapPropKind.SingingShards => new(0x8B5CE6FF, 0xC3A8FAFF, 20f),
        MapPropKind.ResonantVein => new(0x5FC8E8FF, 0xC4F2FFFF, 20f),
        MapPropKind.CinderChimney => new(0x2E2527FF, 0x1A1315FF, 26f),
        MapPropKind.ObsidianBlades => new(0x1C1A2AFF, 0x3A3A5CFF, 20f),
        MapPropKind.CooledFlow => new(0x2E2527FF, 0x1A1315FF, 24f),
        MapPropKind.EmberGeode => new(0x2E2527FF, 0x1A1315FF, 22f),
        MapPropKind.SlagheartVein => new(0x2E2527FF, 0x1A1315FF, 22f),
        MapPropKind.GreatRock => new(0x52606DFF, 0x2B333BFF, 21f),
        MapPropKind.CrackedWall => new(0x6B5F55FF, 0x2B2420FF, 18f),
        MapPropKind.None or MapPropKind.OakTree or MapPropKind.PineTree or MapPropKind.SnowPine or MapPropKind.PalmTree
            or MapPropKind.BirchTree or MapPropKind.WillowTree or MapPropKind.DeadTree or MapPropKind.Bush
            or MapPropKind.Cactus or MapPropKind.Boulder or MapPropKind.AncientShrine or MapPropKind.AcaciaTree
            or MapPropKind.CherryBlossomTree or MapPropKind.DryBush or MapPropKind.DuneGrass or MapPropKind.FallenBranch
            or _ => new(0x64748BFF, 0x334155FF, 20f),
    };

    public CavernPropEntry Put(int worldX, int worldY, MapPropKind kind, float x, float y, float scale, bool isSolid) =>
        new(
            Chunk2D.ToChunkCoord(worldX),
            Chunk2D.ToChunkCoord(worldY),
            MapProp.Create(
                kind,
                new PropSite((Chunk2D.ToLocalCoord(worldX), Chunk2D.ToLocalCoord(worldY)), new Vector2(x, y)),
                this.Radius * scale,
                isSolid,
                new PropColors(Primary: this.Primary, Secondary: this.Secondary),
                scale));
}

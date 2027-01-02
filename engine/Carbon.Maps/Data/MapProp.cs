// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;

namespace Carbon.Maps.Data;

/// <summary>
/// Unmanaged record struct describing a physical or decorative environmental entity placed within a map chunk.
/// Follows DDD principles with clear domain categorization, destructibility parameters, canopy occlusion,
/// and trunk-vs-canopy physical collision separation (3-layer architecture). Zero heap allocations.
/// </summary>
public readonly record struct MapProp(
    MapPropKind Type,
    PropCategory Category,
    PropDestructibility Destructibility,
    int LocalTileX,
    int LocalTileY,
    float WorldPositionX,
    float WorldPositionY,
    float Radius,
    float CollisionRadius,
    float CanopyRadius,
    float CanopyOffsetY,
    bool IsSolid,
    uint ColorPrimary,
    uint ColorSecondary,
    float Scale)
{
    /// <summary>
    /// Gets how far a tree has grown back (ADR-040 D1). Always <see cref="TreeGrowthStage.Mature"/> for props that are not
    /// trees and for trees as generated.
    /// </summary>
    public TreeGrowthStage GrowthStage { get; init; }

    /// <summary>Gets whether the prop stands at a stage with a trunk and canopy (mature or young).</summary>
    public bool IsFullStage => this.GrowthStage is TreeGrowthStage.Mature or TreeGrowthStage.Young;

    /// <summary>
    /// Gets the world coordinate vector of this prop ground base.
    /// </summary>
    public Vector2 WorldPosition => new(this.WorldPositionX, this.WorldPositionY);

    /// <summary>
    /// Gets the world coordinate center of this prop's physical collider (for trees, aligned with the trunk/stump base).
    /// </summary>
    public Vector2 CollisionCenter => IsTree(this.Type)
        ? new Vector2(this.WorldPositionX, this.WorldPositionY + (12f * (this.Radius > 0.1f ? this.Radius / 24f : this.Scale)))
        : this.StandsOnOrigin ? new Vector2(this.WorldPositionX, this.WorldPositionY - (this.CollisionRadius * 0.5f)) : this.WorldPosition;

    /// <summary>
    /// Gets a value indicating whether the prop's art is drawn up from its origin (the cactus): its footprint is the
    /// origin, and its collider and marks are lifted with the art.
    /// </summary>
    public bool StandsOnOrigin => this.Type != MapPropKind.None && SpecFor(this.Type).Anchor == FootprintAnchor.Origin;

    /// <summary>
    /// Gets a value indicating whether this prop acts as a physical collision obstacle on the ground.
    /// Standing trees and felled tree stumps collide at their trunk base (<see cref="CollisionRadius"/>); saplings do not.
    /// </summary>
    public bool HasCollision => this.IsSolid && this.CollisionRadius > 0.001f && !this.Destructibility.IsDestroyed && this.GrowthStage != TreeGrowthStage.Sapling;

    /// <summary>
    /// Gets a value indicating whether this prop possesses an overhead leafy canopy or roof foliage.
    /// </summary>
    public bool HasCanopy => this.CanopyRadius > 0.001f && !this.Destructibility.IsDestroyed && this.IsFullStage;

    /// <summary>
    /// Gets the vertical anchor coordinate in world space used for 2.5D depth sorting (Layer 2).
    /// Represents the bottom-most ground contact footprint where the prop anchors into the terrain.
    /// In top-down / 2.5D rendering, objects with smaller footprints are drawn earlier (north/back),
    /// while objects with larger footprints are drawn later (south/front).
    /// </summary>
    private enum FootprintAnchor : byte
    {
        Origin,
        ScaledOffset,
        Radius,
        CollisionOrRadius,
    }

    private readonly record struct PropSpec(
        PropCategory Category,
        bool IsTree,
        PropDestructibility Destructibility,
        FootprintAnchor Anchor,
        float FootprintOffsetY);

    private static readonly PropSpec s_defaultPropSpec = new(
        PropCategory.Structure,
        IsTree: false,
        PropDestructibility.Create(160f, 1),
        FootprintAnchor.CollisionOrRadius,
        0f);

    private static readonly PropSpec[] s_propSpecs =
    [
        new(PropCategory.Structure, false, PropDestructibility.Indestructible, FootprintAnchor.Origin, 0f),           // 0: None
        new(PropCategory.Flora, true, PropDestructibility.Create(620f, 1), FootprintAnchor.ScaledOffset, 14f),      // 1: OakTree
        new(PropCategory.Flora, true, PropDestructibility.Create(860f, 2), FootprintAnchor.ScaledOffset, 20f),      // 2: PineTree
        new(PropCategory.Flora, true, PropDestructibility.Create(860f, 2), FootprintAnchor.ScaledOffset, 20f),      // 3: SnowPine
        new(PropCategory.Flora, true, PropDestructibility.Create(620f, 1), FootprintAnchor.ScaledOffset, 26f),      // 4: PalmTree
        new(PropCategory.Flora, true, PropDestructibility.Create(620f, 1), FootprintAnchor.ScaledOffset, 22f),      // 5: BirchTree
        new(PropCategory.Flora, true, PropDestructibility.Create(620f, 1), FootprintAnchor.ScaledOffset, 20f),      // 6: WillowTree
        new(PropCategory.Flora, false, PropDestructibility.Create(90f, 0), FootprintAnchor.ScaledOffset, 18f),      // 7: DeadTree
        new(PropCategory.Flora, false, PropDestructibility.Create(90f, 0), FootprintAnchor.Origin, 0f),             // 8: Cactus
        new(PropCategory.Flora, false, PropDestructibility.Create(90f, 0), FootprintAnchor.Radius, 0f),             // 9: Bush
        new(PropCategory.Flora, false, PropDestructibility.Create(90f, 0), FootprintAnchor.Radius, 0f),             // 10: MushroomCluster
        new(PropCategory.Mineral, false, PropDestructibility.Create(820f, 1), FootprintAnchor.CollisionOrRadius, 0f), // 11: CopperVein
        new(PropCategory.Mineral, false, PropDestructibility.Create(1250f, 2), FootprintAnchor.CollisionOrRadius, 0f), // 12: IronVein
        new(PropCategory.Mineral, false, PropDestructibility.Create(1800f, 3), FootprintAnchor.CollisionOrRadius, 0f), // 13: GoldVein
        new(PropCategory.Mineral, false, PropDestructibility.Create(820f, 1), FootprintAnchor.CollisionOrRadius, 0f), // 14: CoalDeposit
        new(PropCategory.Mineral, false, PropDestructibility.Create(1800f, 3), FootprintAnchor.CollisionOrRadius, 0f), // 15: SilverVein (silverthorn, ADR-053)
        new(PropCategory.Mineral, false, PropDestructibility.Create(1800f, 3), FootprintAnchor.CollisionOrRadius, 0f), // 16: CrystalCluster
        new(PropCategory.Mineral, false, PropDestructibility.Create(820f, 1), FootprintAnchor.CollisionOrRadius, 0f), // 17: Boulder
        new(PropCategory.Mineral, false, PropDestructibility.Create(1800f, 3), FootprintAnchor.CollisionOrRadius, 0f), // 18: BasaltPillar
        new(PropCategory.Structure, false, PropDestructibility.Indestructible, FootprintAnchor.ScaledOffset, 20f),  // 19: AncientShrine
        new(PropCategory.Flora, true, PropDestructibility.Create(620f, 1), FootprintAnchor.ScaledOffset, 18f),      // 20: AcaciaTree
        new(PropCategory.Flora, true, PropDestructibility.Create(860f, 2), FootprintAnchor.ScaledOffset, 16f),      // 21: CherryBlossomTree
        new(PropCategory.Mineral, false, PropDestructibility.Create(1800f, 3), FootprintAnchor.CollisionOrRadius, 0f), // 22: GlacialCrystal
        new(PropCategory.Flora, false, PropDestructibility.Create(90f, 0), FootprintAnchor.Radius, 0f),             // 23: DryBush
        new(PropCategory.Flora, false, PropDestructibility.Create(90f, 0), FootprintAnchor.Radius, 0f),             // 24: DuneGrass
        new(PropCategory.Mineral, false, PropDestructibility.Create(10f, 0), FootprintAnchor.Radius, 0f),           // 25: LooseStones
        new(PropCategory.Flora, false, PropDestructibility.Create(10f, 0), FootprintAnchor.Radius, 0f),             // 26: FallenBranch
        new(PropCategory.Mineral, false, PropDestructibility.Create(2300f, 4), FootprintAnchor.CollisionOrRadius, 0f), // 27: EmberiteVein
        new(PropCategory.Mineral, false, PropDestructibility.Create(2800f, 5), FootprintAnchor.CollisionOrRadius, 0f), // 28: StarfallVein
        new(PropCategory.Mineral, false, PropDestructibility.Create(35f, 0), FootprintAnchor.Radius, 0f),            // 29: BonePile
        new(PropCategory.Flora, false, PropDestructibility.Create(40f, 0), FootprintAnchor.Radius, 0f),              // 30: CobwebCluster
        new(PropCategory.Structure, false, PropDestructibility.Indestructible, FootprintAnchor.ScaledOffset, 18f),   // 31: SoulBrazier
        new(PropCategory.Mineral, false, PropDestructibility.Create(640f, 1), FootprintAnchor.CollisionOrRadius, 0f), // 32: StalagmiteSpire
        new(PropCategory.Mineral, false, PropDestructibility.Create(95f, 0), FootprintAnchor.Radius, 0f),            // 33: FloorSpikeTrap
        new(PropCategory.Flora, false, PropDestructibility.Create(85f, 0), FootprintAnchor.Radius, 0f),              // 34: ToxicSporeVent
        new(PropCategory.Structure, false, PropDestructibility.Indestructible, FootprintAnchor.Radius, 0f),        // 35: IcicleCluster
        new(PropCategory.Structure, false, PropDestructibility.Indestructible, FootprintAnchor.Radius, 0f),        // 36: FrozenBones
        new(PropCategory.Structure, false, PropDestructibility.Indestructible, FootprintAnchor.Radius, 0f),        // 37: BuriedPillar
        new(PropCategory.Structure, false, PropDestructibility.Indestructible, FootprintAnchor.Radius, 0f),        // 38: SandDrift
        new(PropCategory.Structure, false, PropDestructibility.Indestructible, FootprintAnchor.Radius, 0f),        // 39: CaveRoots
        new(PropCategory.Structure, false, PropDestructibility.Indestructible, FootprintAnchor.Radius, 0f),        // 40: GlowCaps
        new(PropCategory.Structure, false, PropDestructibility.Indestructible, FootprintAnchor.Radius, 0f),        // 41: EmberCrack
        new(PropCategory.Structure, false, PropDestructibility.Indestructible, FootprintAnchor.Radius, 0f),        // 42: BasaltShards
        new(PropCategory.Mineral, false, PropDestructibility.Create(95f, 0), FootprintAnchor.Radius, 0f),            // 43: FrostRimeTrap
        new(PropCategory.Mineral, false, PropDestructibility.Create(95f, 0), FootprintAnchor.Radius, 0f),            // 44: SandBladeTrap
        new(PropCategory.Mineral, false, PropDestructibility.Create(95f, 0), FootprintAnchor.Radius, 0f),            // 45: EmberVent
        new(PropCategory.Mineral, false, PropDestructibility.Create(13120f, 1), FootprintAnchor.CollisionOrRadius, 0f), // 46: Motherlode, sized by its ore
        new(PropCategory.Structure, false, PropDestructibility.Indestructible, FootprintAnchor.Radius, 0f),        // 47: GiantGlowcap
        new(PropCategory.Structure, false, PropDestructibility.Indestructible, FootprintAnchor.Radius, 0f),        // 48: MossyBoulder
        new(PropCategory.Structure, false, PropDestructibility.Indestructible, FootprintAnchor.Radius, 0f),        // 49: SporePods
        new(PropCategory.Structure, false, PropDestructibility.Indestructible, FootprintAnchor.Radius, 0f),        // 50: DripstoneCluster
        new(PropCategory.Flora, false, PropDestructibility.Create(90f, 0), FootprintAnchor.Radius, 0f), // 51: GlowcapBed
        new(PropCategory.Structure, false, PropDestructibility.Indestructible, FootprintAnchor.Radius, 0f),        // 52: DrownedPillar
        new(PropCategory.Structure, false, PropDestructibility.Indestructible, FootprintAnchor.Radius, 0f),        // 53: LightReeds
        new(PropCategory.Structure, false, PropDestructibility.Indestructible, FootprintAnchor.Radius, 0f),        // 54: WaveWornRock
        new(PropCategory.Structure, false, PropDestructibility.Indestructible, FootprintAnchor.Radius, 0f),        // 55: ShellHeap
        new(PropCategory.Mineral, false, PropDestructibility.Create(820f, 1), FootprintAnchor.CollisionOrRadius, 0f), // 56: PearlClam
        new(PropCategory.Structure, false, PropDestructibility.Indestructible, FootprintAnchor.Radius, 0f),        // 57: CrystalSpire
        new(PropCategory.Structure, false, PropDestructibility.Indestructible, FootprintAnchor.Radius, 0f),        // 58: CrystalFan
        new(PropCategory.Mineral, false, PropDestructibility.Create(1800f, 3), FootprintAnchor.CollisionOrRadius, 0f), // 59: GeodeBoulder
        new(PropCategory.Structure, false, PropDestructibility.Indestructible, FootprintAnchor.Radius, 0f),        // 60: SingingShards
        new(PropCategory.Mineral, false, PropDestructibility.Create(1800f, 3), FootprintAnchor.CollisionOrRadius, 0f), // 61: ResonantVein
        new(PropCategory.Structure, false, PropDestructibility.Indestructible, FootprintAnchor.Radius, 0f),        // 62: CinderChimney
        new(PropCategory.Structure, false, PropDestructibility.Indestructible, FootprintAnchor.Radius, 0f),        // 63: ObsidianBlades
        new(PropCategory.Structure, false, PropDestructibility.Indestructible, FootprintAnchor.Radius, 0f),        // 64: CooledFlow
        new(PropCategory.Structure, false, PropDestructibility.Indestructible, FootprintAnchor.Radius, 0f),        // 65: EmberGeode
        new(PropCategory.Mineral, false, PropDestructibility.Create(2300f, 4), FootprintAnchor.CollisionOrRadius, 0f), // 66: SlagheartVein
    ];

    // Its durability and tier are those of the weakest mines; the generator sets those of the place (ADR-228 D4).
    private static readonly PropSpec s_greatRockSpec = new(
        PropCategory.Mineral, false, PropDestructibility.Create(1640f, 2), FootprintAnchor.CollisionOrRadius, 0f);

    // Harvest tier 3: a charge of that tier or higher breaks it, and no pick does (ADR-228 D11).
    private static readonly PropSpec s_crackedWallSpec = new(
        PropCategory.Mineral, false, PropDestructibility.Create(1000f, 3), FootprintAnchor.CollisionOrRadius, 0f);

    private static ref readonly PropSpec SpecFor(MapPropKind type)
    {
        if (type == MapPropKind.CrackedWall)
        {
            return ref s_crackedWallSpec;
        }

        if (type == MapPropKind.GreatRock)
        {
            return ref s_greatRockSpec;
        }

        uint idx = (uint)type;
        return ref idx < (uint)s_propSpecs.Length ? ref s_propSpecs[idx] : ref s_defaultPropSpec;
    }

    /// <summary>Gets the bottom-most ground contact footprint where the prop anchors into the terrain.</summary>
    public float GroundFootprintY
    {
        get
        {
            ref readonly PropSpec spec = ref SpecFor(this.Type);
            return spec.Anchor switch
            {
                FootprintAnchor.Origin => this.WorldPositionY,
                FootprintAnchor.ScaledOffset => this.WorldPositionY + (spec.FootprintOffsetY * this.Scale),
                FootprintAnchor.Radius => this.WorldPositionY + this.Radius,
                FootprintAnchor.CollisionOrRadius or _ => this.WorldPositionY + (this.CollisionRadius > 0.001f ? this.CollisionRadius : this.Radius),
            };
        }
    }

    /// <summary>
    /// Returns this prop with <paramref name="currentDurability"/> left of it at <paramref name="stage"/>. It keeps its
    /// maximum and harvest tier, unless the stage is another one: each stage of a tree has its own (ADR-040 D1).
    /// </summary>
    /// <param name="currentDurability">Durability left.</param>
    /// <param name="isDestroyed">Whether nothing is left standing.</param>
    /// <param name="stage">The growth stage it is at now.</param>
    public MapProp WithRemaining(float currentDurability, bool isDestroyed, TreeGrowthStage stage)
    {
        PropDestructibility basis = this.Destructibility;
        if (stage != this.GrowthStage)
        {
            // Stumps and saplings need no tool; young and mature trees ask the tier of their kind.
            byte stageTier = stage is TreeGrowthStage.Stump or TreeGrowthStage.Sapling
                ? (byte)0
                : BaselineDestructibility(this.Type).HarvestTier;
            float stageMax = stage == TreeGrowthStage.Mature
                ? MathF.Max(BaselineDestructibility(this.Type).MaxDurability, MathF.Max(1f, currentDurability))
                : MathF.Max(1f, currentDurability);
            basis = basis with { MaxDurability = stageMax, HarvestTier = stageTier };
        }

        float clamped = isDestroyed ? 0f : Math.Clamp(currentDurability, 0f, MathF.Max(1f, basis.MaxDurability));
        return this with
        {
            Destructibility = basis with { CurrentDurability = clamped, IsDestroyed = isDestroyed || clamped <= 0f },
            GrowthStage = stage,
        };
    }

    /// <summary>Gets the durability and harvest tier a prop of <paramref name="type"/> is generated with (full health).</summary>
    /// <param name="type">The prop type.</param>
    /// <returns>The baseline state.</returns>
    public static PropDestructibility BaselineDestructibility(MapPropKind type) => SpecFor(type).Destructibility;

    /// <summary>Gets whether <paramref name="type"/> is a standing tree (it has a canopy and a trunk collider).</summary>
    /// <param name="type">The prop type.</param>
    /// <returns><see langword="true"/> for a tree.</returns>
    public static bool IsTree(MapPropKind type) => SpecFor(type).IsTree;

    /// <summary>Gets the category of a prop type: flora, mineral (stone and ore) or structure (landmarks).</summary>
    /// <param name="type">The prop type.</param>
    /// <returns>The category.</returns>
    public static PropCategory CategoryOf(MapPropKind type) => SpecFor(type).Category;

    /// <summary>
    /// Creates a prop, inferring its category, destructibility, collision radius and canopy from its type.
    /// </summary>
    /// <param name="type">The prop type.</param>
    /// <param name="site">Where it stands.</param>
    /// <param name="radius">Its radius; of a tree, the canopy's.</param>
    /// <param name="isSolid">Whether it blocks the way; a tree collides at its trunk whatever this says.</param>
    /// <param name="colors">The colors it is drawn with.</param>
    /// <param name="scale">How large it is drawn.</param>
    public static MapProp Create(MapPropKind type, in PropSite site, float radius, bool isSolid, PropColors colors, float scale = 1.0f)
    {
        bool isTree = IsTree(type);
        PropCategory category = CategoryOf(type);
        PropDestructibility destruct = BaselineDestructibility(type);

        float collisionRadius = isTree ? (8f * scale) : (isSolid ? radius : 0f);
        float canopyRadius = isTree ? radius : 0f;
        float canopyOffsetY = isTree ? (-22f * scale) : 0f;

        return new MapProp(
            type,
            category,
            destruct,
            LocalTileX: site.LocalTile.X,
            LocalTileY: site.LocalTile.Y,
            WorldPositionX: site.Position.X,
            WorldPositionY: site.Position.Y,
            radius,
            collisionRadius,
            canopyRadius,
            canopyOffsetY,
            isSolid,
            ColorPrimary: colors.Primary,
            ColorSecondary: colors.Secondary,
            scale);
    }
}

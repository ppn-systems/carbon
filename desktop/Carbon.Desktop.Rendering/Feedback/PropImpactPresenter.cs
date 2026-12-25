// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Desktop.Abstractions.Audio;
using Carbon.Desktop.Abstractions.Events;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Abstractions.World.Combat;
using Carbon.Desktop.Rendering.World;
using Carbon.Desktop.Rendering.World.Props;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Animation.Poses;
using Carbon.Maps.Building;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Props;
using Carbon.Maps.Props.Growth;

namespace Carbon.Desktop.Rendering.Feedback;

/// <summary>
/// Shows the blows on trees, rocks and walls. The hero's own blow is the first change in a running swing that lies within
/// the tool's reach and within 60 degrees of the aim; it waits until the swing reaches its contact picture, and then lean,
/// flash, chips, number and sound start in one frame and the swing holds. Blows of others are shown as they arrive.
/// </summary>
internal sealed class PropImpactPresenter(CombatFeedbackTracker feedback, ImpactPresenter swing, IVectorArtLibrary? art, LootDropTracker loot)
{
    /// <summary>Seconds the swing holds on a blow.</summary>
    public const float HoldSeconds = 0.04f;

    /// <summary>Seconds the swing holds on the last blow.</summary>
    public const float LastHoldSeconds = 0.07f;

    /// <summary>Seconds a struck prop moves.</summary>
    public const float ShakeSeconds = 0.26f;

    // Cosine of the 60 degrees either side of the aim.
    private const float AimCone = 0.5f;

    private const float BarSeconds = 3.5f;
    private const float ThudTrauma = 0.18f;
    private const float ThudTraumaUnits = 192f;
    private const float FallenCrownUnits = 34f;
    private const float LeafStepSeconds = 0.0667f;
    private const float CrackSeconds = 0.133f;

    // Tree falls share the loot tracker's notes with monster deaths; the high bit keeps their ids apart.
    private static readonly ulong s_felled = 1UL << 63;


    private readonly PropChipColors _colors = new(art);
    private readonly FallingProps _falls = new();

    private readonly ContactQueue<PropImpactEvent> _own = new();
    private readonly List<PropImpactEvent> _drained = new(16);
    private readonly Dictionary<long, PropHitState> _hits = new(32);
    private readonly List<long> _expired = new(16);
    private bool _running;
    private bool _claimed;
    private float _remaining;
    private ActionAnimationKind _kind;
    private byte _combo;
    private ImpactFeelOptions _feel;
    private bool _low;

    /// <summary>Gets or sets the audio sink told about every blow as it is shown (ADR-057), or <see langword="null"/>.</summary>
    public IWorldSoundSink? SoundSink { get; set; }

    /// <summary>Gets the props that are gone from the map and still on their way out of the picture.</summary>
    public FallingProps Falls => _falls;

    /// <summary>Gets the colours a struck prop throws.</summary>
    public PropChipColors Colors => _colors;

    /// <summary>Takes the colours of what is thrown from <paramref name="art"/>, as after the art was loaded again.</summary>
    public void UseArt(IVectorArtLibrary? art) => _colors.UseArt(art);

    /// <summary>Drains this frame's blows, shows those that reached contact and ages the marks of earlier ones.</summary>
    /// <param name="combat">The hero's swing and the blows.</param>
    /// <param name="terrain">The world struck.</param>
    /// <param name="dt">Frame seconds.</param>
    /// <param name="animTime">The renderer's clock.</param>
    /// <param name="feel">ReduceMotion keeps a tree standing; Screen Shake off keeps the view still.</param>
    /// <param name="low">Whether the Low preset leaves out what falls and flies.</param>
    public void Update(IWorldReadModel combat, IWorldTerrainView terrain, float dt, float animTime, ImpactFeelOptions feel = default, bool low = false)
    {
        ArgumentNullException.ThrowIfNull(combat);
        ArgumentNullException.ThrowIfNull(terrain);

        _feel = feel;
        _low = low;
        this.Age(dt);
        _falls.Update(dt);
        this.FollowSwing(combat);
        _drained.Clear();
        combat.DrainPropImpactEvents(_drained);
        ActionState action = combat.CurrentAction;
        StructureCatalog? structures = combat.StructureDefinitions;
        for (int i = 0; i < _drained.Count; i++)
        {
            PropImpactEvent impact = BuiltOf(_drained[i], structures);
            bool own = this.Claims(in impact, combat, terrain);
            float wait = own ? ContactQueue<PropImpactEvent>.SecondsUntilContact(in action, ownBlow: true) : 0f;
            if (impact.IsDestroyed)
            {
                this.StartLeaving(in impact, own, wait, terrain, animTime);
            }

            if (own)
            {
                _own.Add(in impact, wait);
            }
            else
            {
                this.Show(in impact, own: false, combat, terrain, animTime);
            }
        }

        _own.Advance(dt);
        while (_own.TryTakeDue(out PropImpactEvent due))
        {
            this.Show(in due, own: true, combat, terrain, animTime);
        }

        while (_falls.TryTakeThud(out FallingProp landed))
        {
            this.Land(in landed, terrain);
        }
    }

    /// <summary>Forgets everything, as on entering another world.</summary>
    public void Clear()
    {
        _own.Clear();
        _falls.Clear();
        _hits.Clear();
    }

    /// <summary>Gets whether the tile at (<paramref name="tileX"/>, <paramref name="tileY"/>) was just struck.</summary>
    public bool TryGetHit(int tileX, int tileY, out PropHitState state) => _hits.TryGetValue(Key(tileX, tileY), out state);

    /// <summary>
    /// Gets the prop on a tile as it was before the hero's blow that still waits for the blade: until then it is drawn so.
    /// </summary>
    public bool TryGetUnstruck(int tileX, int tileY, out MapProp prop)
    {
        bool found = _own.TryFind(
            Key(tileX, tileY),
            static (impact, key) => !impact.IsDestroyed && impact.Previous.Type != MapPropKind.None && Key(impact.TileX, impact.TileY) == key,
            out PropImpactEvent waiting);
        prop = waiting.Previous;
        return found;
    }

    // A swing is new when one starts, or when its remaining time grows again.
    private void FollowSwing(IWorldCombatView combat)
    {
        ActionState action = combat.CurrentAction;
        float remaining = action.IsActive ? action.RemainingSeconds : combat.AttackSwingTimer;
        bool running = remaining > 0f;
        if (running && (!_running || action.Kind != _kind || action.ComboStep != _combo || remaining > _remaining + 1e-4f))
        {
            _claimed = false;
        }

        _running = running;
        _remaining = remaining;
        _kind = action.Kind;
        _combo = action.ComboStep;
    }

    private bool Claims(in PropImpactEvent impact, IWorldCombatView combat, IWorldTerrainView terrain)
    {
        if (!_running || _claimed)
        {
            return false;
        }

        float tileSize = terrain.ChunkWorld.TileSize;
        Vector2 player = terrain.LocalPlayerInterpolatedPosition;
        if (!ToolReach.IsWithin(player, impact.TileX, impact.TileY, tileSize))
        {
            return false;
        }

        Vector2 toTile = new Vector2((impact.TileX + 0.5f) * tileSize, (impact.TileY + 0.5f) * tileSize) - player;
        Vector2 aim = combat.LastAttackDirection;
        if (toTile.LengthSquared() > 1e-4f && aim.LengthSquared() > 1e-4f &&
            Vector2.Dot(Vector2.Normalize(toTile), Vector2.Normalize(aim)) < AimCone)
        {
            return false;
        }

        _claimed = true;
        return true;
    }

    private void Show(in PropImpactEvent impact, bool own, IWorldCombatView combat, IWorldTerrainView terrain, float animTime)
    {
        _hits[Key(impact.TileX, impact.TileY)] = new PropHitState(ShakeSeconds, impact.IsDestroyed ? 0f : BarSeconds, AwayFrom(in impact, own, terrain));
        bool structure = impact.Category == PropCategory.Structure;
        // With Reduce Motion nothing is thrown: a blow is its flash, its sound and its number.
        if (!_feel.ReduceMotion)
        {
            feedback.Debris.SpawnImpactDebris(in impact, animTime, _colors);
        }
        this.SoundSink?.OnPropImpact(in impact, own);

        // Low shows the stump at once: the tree is heard with the axe that fells it.
        if (_low && impact.IsDestroyed && KindOf(impact.Previous) is PropFallKind.Tree or PropFallKind.YoungTree)
        {
            this.SoundSink?.OnTreeLanded(impact.Previous.WorldPosition);
        }

        if (!structure && !impact.WasTierBlocked && impact.DamageDealt > 0.5f)
        {
            CombatFeedbackEvent number = new(impact.WorldPosition, impact.DamageDealt, IsCritical: false, IsHeal: false);
            feedback.Texts.Add(in number, CombatTextFeed.ColorFor(in number));
        }

        if (!impact.IsDestroyed && !impact.WasTierBlocked && !_low && !_feel.ReduceMotion && impact.Previous.HasCanopy)
        {
            this.ShakeLeavesOff(in impact);
        }

        if (!own || impact.WasTierBlocked)
        {
            return;
        }

        // The hero's own chop or strike also throws splinters or chips along the swing.
        if (!_feel.ReduceMotion)
        {
            feedback.Debris.SpawnStrikeBurst(
                impact.WorldPosition + new Vector2(0f, -6f),
                combat.LastAttackDirection,
                impact.Category == PropCategory.Mineral ? ImpactMaterial.Stone : ImpactMaterial.Wood,
                impact.IsDestroyed ? 1.4f : 1f);
        }

        ActionState action = combat.CurrentAction;
        swing.HoldSwing(in action, impact.IsDestroyed ? LastHoldSeconds : HoldSeconds);
    }

    // The map has let go of the prop already: it is held in the picture until the blade arrives, and then leaves.
    private void StartLeaving(in PropImpactEvent impact, bool own, float wait, IWorldTerrainView terrain, float animTime)
    {
        MapProp prop = impact.Previous;
        if (impact.Category == PropCategory.Structure || KindOf(in prop) is not PropFallKind kind)
        {
            return;
        }

        // Low shows the stump at once: nothing leaves the picture.
        if (_low)
        {
            return;
        }

        bool tree = PropFallPose.ThudSeconds(kind) > 0f;

        Vector2 fromStriker = own ? prop.WorldPosition - terrain.LocalPlayerInterpolatedPosition : Vector2.Zero;
        BuildingGrid buildings = terrain.ChunkWorld.Buildings;
        bool wallLeft = buildings.IsSolidAt(impact.TileX - 1, impact.TileY) || buildings.IsSolidAt(impact.TileX - 2, impact.TileY);
        bool wallRight = buildings.IsSolidAt(impact.TileX + 1, impact.TileY) || buildings.IsSolidAt(impact.TileX + 2, impact.TileY);
        uint hash = unchecked((uint)((impact.TileX * 73856093) ^ (impact.TileY * 19349663)));
        int side = FallingProps.SideFor(fromStriker, wallLeft, wallRight, hash);
        _falls.Add(in prop, impact.TileX, impact.TileY, kind, side, -wait);

        if (tree || kind == PropFallKind.Rock)
        {
            // The logs start their arc when the tree meets the ground, the ore when the rock breaks.
            float gives = tree ? PropFallPose.ThudSeconds(kind) : PropFallPose.EndSeconds(kind);
            loot.NoteDeath(s_felled | (ulong)Key(impact.TileX, impact.TileY), prop.WorldPosition, animTime + wait + gives);
        }

        if (_feel.ReduceMotion)
        {
            return;
        }

        switch (kind)
        {
            case PropFallKind.Rock:
                feedback.Debris.SpawnRubble(prop.Type, GroundOf(in prop), wait + PropFallPose.EndSeconds(kind), _colors);
                break;
            case PropFallKind.Pressed:
                feedback.Debris.SpawnCells(GroundOf(in prop), 8, _colors.Of(prop.Type, 0), _colors.Of(prop.Type, 1), wait, hash);
                break;
            case PropFallKind.Tree:
            case PropFallKind.YoungTree:
            default:
                this.DropLeavesAlongTheFall(in prop, kind, side, wait, hash);
                break;
        }
    }

    private void ShakeLeavesOff(in PropImpactEvent impact)
    {
        uint seed = unchecked((uint)((impact.TileX * 19349663) ^ (impact.TileY * 83492791)));
        MapPropKind kind = impact.Previous.Type;
        feedback.Debris.SpawnCells(GroundOf(impact.Previous), 3 + (int)(seed % 3U), _colors.Of(kind, 0), _colors.Of(kind, 1),
            PropStrikeMotion.CrownDelaySeconds, seed, height: -impact.Previous.CanopyOffsetY);
    }

    // One leaf cell for each step of the topple, from where the crown is then.
    private void DropLeavesAlongTheFall(in MapProp prop, PropFallKind kind, int side, float wait, uint hash)
    {
        float stretch = PropFallPose.ThudSeconds(kind) / PropFallPose.ThudSeconds(PropFallKind.Tree);
        for (int step = 1; step <= 7; step++)
        {
            float t = (CrackSeconds + (step * LeafStepSeconds)) * stretch;
            float radians = PropFallPose.Sample(kind, t, reduceMotion: false).Radians;
            float reach = -prop.CanopyOffsetY * (kind == PropFallKind.YoungTree ? 0.6f : 1f);
            Vector2 under = GroundOf(in prop) + new Vector2(side * MathF.Sin(radians) * reach, 0f);
            feedback.Debris.SpawnCells(under, 1, _colors.Of(prop.Type, step), _colors.Of(prop.Type, 0), wait + t, hash + (uint)step, height: MathF.Cos(radians) * reach);
        }
    }

    private void Land(in FallingProp fallen, IWorldTerrainView terrain)
    {
        Vector2 foot = GroundOf(fallen.Prop);
        Vector2 crown = foot + new Vector2(fallen.Side * FallenCrownUnits * (fallen.Kind == PropFallKind.YoungTree ? 0.6f : 1f), 0f);
        this.SoundSink?.OnTreeLanded(crown);
        if (_feel.ReduceMotion)
        {
            return;
        }

        uint seed = unchecked((uint)((fallen.TileX * 73856093) ^ fallen.TileY));
        feedback.Debris.SpawnDust((foot + crown) * 0.5f, 12, 0f, seed);
        feedback.Debris.SpawnCells(crown, 10, _colors.Of(fallen.Prop.Type, 0), _colors.Of(fallen.Prop.Type, 1), 0f, seed + 1U);
        if (_feel.ScreenShake && Vector2.DistanceSquared(terrain.LocalPlayerInterpolatedPosition, foot) <= ThudTraumaUnits * ThudTraumaUnits)
        {
            swing.AddTrauma(ThudTrauma);
        }
    }

    private static PropImpactEvent BuiltOf(in PropImpactEvent impact, StructureCatalog? structures) =>
        structures is not null && impact.Structure != StructureKind.None && structures.TryGet(impact.Structure, out StructureDefinition definition)
            ? impact with { Material = definition.Material }
            : impact;

    // The ground line under a prop's middle, where its dust, chunks and leaves come down.
    private static Vector2 GroundOf(in MapProp prop) => prop.WorldPosition + new Vector2(0f, prop.Radius * 0.5f);

    private static PropFallKind? KindOf(in MapProp prop)
    {
        if (prop.Type == MapPropKind.None)
        {
            return null;
        }

        if (MapProp.IsTree(prop.Type))
        {
            return prop.GrowthStage switch
            {
                TreeGrowthStage.Mature => PropFallKind.Tree,
                TreeGrowthStage.Young => PropFallKind.YoungTree,
                TreeGrowthStage.Sapling or TreeGrowthStage.Stump or _ => null,
            };
        }

        return prop.Category == PropCategory.Mineral ? PropFallKind.Rock : PropFallKind.Pressed;
    }

    private static int AwayFrom(in PropImpactEvent impact, bool own, IWorldTerrainView terrain) =>
        own && impact.WorldPosition.X < terrain.LocalPlayerInterpolatedPosition.X ? -1 : 1;

    private void Age(float dt)
    {
        _expired.Clear();
        foreach (KeyValuePair<long, PropHitState> kvp in _hits)
        {
            float shake = MathF.Max(0f, kvp.Value.ShakeTimer - dt);
            float bar = MathF.Max(0f, kvp.Value.BarTimer - dt);
            if (shake <= 0f && bar <= 0f)
            {
                _expired.Add(kvp.Key);
            }
            else
            {
                _hits[kvp.Key] = new PropHitState(shake, bar, kvp.Value.Away);
            }
        }

        for (int i = 0; i < _expired.Count; i++)
        {
            _ = _hits.Remove(_expired[i]);
        }
    }

    private static long Key(int tileX, int tileY) => ((long)tileX << 32) | (uint)tileY;
}

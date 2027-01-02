// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.App.Abstractions.Audio;
using Carbon.App.Abstractions.Events;
using Carbon.App.Abstractions.World.Combat;
using Carbon.App.Abstractions.World.Ports;
using Carbon.App.Rendering.Common;
using Carbon.App.Rendering.Feedback;
using Carbon.App.Rendering.Feedback.NumbersAndImpacts;
using Carbon.App.Rendering.World.Loot;
using Carbon.App.VectorArt;
using Carbon.App.VectorArt.Compiled.Rigs;
using Carbon.Contracts.Maps.Building;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;
using Carbon.Maps.Props;

namespace Carbon.App.Rendering.World.Props;

/// <summary>
/// Shows the blows on trees, rocks and walls. The hero's own blow is the first change in a running swing that lies within
/// the tool's reach and within 60 degrees of the aim; it waits until the swing reaches its contact picture, and then lean,
/// flash, chips, number and sound start in one frame and the swing holds. Blows of others are shown as they arrive. What a
/// last blow takes off the map is handed to <see cref="PropFellingPresenter"/>.
/// </summary>
internal sealed class PropImpactPresenter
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

    private readonly CombatFeedbackTracker _feedback;
    private readonly ImpactPresenter _swing;
    private readonly PropChipColors _colors;
    private readonly PropFellingPresenter _felling;
    private readonly MotherlodeBreakPresenter _lode;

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

    public PropImpactPresenter(CombatFeedbackTracker feedback, ImpactPresenter swing, IVectorArtLibrary? art, LootDropTracker loot)
    {
        _feedback = feedback;
        _swing = swing;
        _colors = new PropChipColors(art);
        _felling = new PropFellingPresenter(feedback.Debris, _colors, loot, swing);
        _lode = new MotherlodeBreakPresenter(feedback.Debris, _colors);
    }

    /// <summary>Gets or sets the audio sink told about every blow as it is shown (ADR-057), or <see langword="null"/>.</summary>
    public IWorldSoundSink? SoundSink
    {
        get => _felling.SoundSink;
        set => _felling.SoundSink = value;
    }

    /// <summary>Gets the props that are gone from the map and still on their way out of the picture.</summary>
    public FallingProps Falls => _felling.Falls;

    /// <summary>Takes the colours of what is thrown from <paramref name="art"/>, as after the art was loaded again.</summary>
    public void UseArt(IVectorArtLibrary? art) => _colors.UseArt(art);

    /// <summary>Drains this frame's blows, shows those that reached contact and ages the marks of earlier ones.</summary>
    /// <param name="combat">The hero's swing.</param>
    /// <param name="events">The blows.</param>
    /// <param name="built">What may stand where a blow landed.</param>
    /// <param name="terrain">The world struck.</param>
    /// <param name="frame">The time, the clock and how much is shown.</param>
    public void Update(
        IWorldCombatView combat,
        IWorldTerrainView terrain,
        ICombatEventFeed events,
        IWorldConstructionView built,
        in PropFrame frame)
    {
        ArgumentNullException.ThrowIfNull(combat);
        ArgumentNullException.ThrowIfNull(terrain);

        float animTime = frame.AnimTime;
        _feel = frame.Feel;
        _low = frame.Low;
        this.Age(frame.Dt);
        _felling.Age(frame.Dt);
        this.FollowSwing(combat);
        _drained.Clear();
        events.DrainPropImpactEvents(_drained);
        ActionState action = combat.Pose.Action;
        StructureCatalog? structures = built.StructureDefinitions;
        for (int i = 0; i < _drained.Count; i++)
        {
            PropImpactEvent impact = BuiltOf(_drained[i], structures);
            bool own = this.Claims(in impact, combat, terrain);
            if (impact.IsDestroyed)
            {
                _felling.Fell(in impact, own, terrain, _low, _feel.ReduceMotion);
            }

            if (own)
            {
                _own.Add(in impact, in action, ownBlow: true);
            }
            else
            {
                this.Show(in impact, own: false, combat, terrain, animTime);
            }
        }

        _own.Follow(in action);
        while (_own.TryTakeDue(out PropImpactEvent due))
        {
            this.Show(in due, own: true, combat, terrain, animTime);
        }

        _felling.Land(terrain, _feel);
    }

    /// <summary>Forgets everything, as on entering another world.</summary>
    public void Clear()
    {
        _own.Clear();
        _felling.Clear();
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
        ActionState action = combat.Pose.Action;
        // Pouring or reaching is no strike: a stranger's chop beside it is not the hero's (ADR-135).
        float swinging = HeroAttackTiming.IsSwing(action.Kind, action.ComboStep) ? action.RemainingSeconds : 0f;
        float remaining = action.IsActive ? swinging : combat.Pose.SwingTimer;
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
        Vector2 aim = combat.Pose.AimDirection;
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
        if (impact.PropType == MapPropKind.GreatRock)
        {
            MapProp rock = impact.Previous;
            _colors.UseMine(GreatRockPainter.MineOf(terrain.ChunkWorld, in rock));
        }

        // With Reduce Motion nothing is thrown: a blow is its flash, its sound and its number.
        if (!_feel.ReduceMotion)
        {
            _feedback.Debris.SpawnImpactDebris(in impact, animTime, _colors);
        }
        this.SoundSink?.OnPropImpact(in impact, own);
        _lode.Show(in impact, terrain.ChunkWorld, terrain.LocalPlayerInterpolatedPosition, this.SoundSink, _feel.ReduceMotion);
        if (impact.IsDestroyed)
        {
            _felling.Release(in impact, animTime, _feel);
        }

        if (_low)
        {
            _felling.HearAtTheBlow(in impact);
        }

        if (!structure && !impact.WasTierBlocked && impact.DamageDealt > 0.5f)
        {
            CombatFeedbackEvent number = new(impact.WorldPosition, impact.DamageDealt, IsCritical: false, IsHeal: false);
            _feedback.Texts.Add(in number, CombatTextFeed.ColorFor(in number));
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
            _feedback.Debris.SpawnStrikeBurst(
                impact.WorldPosition + new Vector2(0f, -6f),
                combat.Pose.AimDirection,
                impact.Category == PropCategory.Mineral ? ImpactMaterial.Stone : ImpactMaterial.Wood,
                impact.IsDestroyed ? 1.4f : 1f);
        }

        ActionState action = combat.Pose.Action;
        _swing.HoldSwing(in action, impact.IsDestroyed ? LastHoldSeconds : HoldSeconds);
    }

    private void ShakeLeavesOff(in PropImpactEvent impact)
    {
        uint seed = unchecked((uint)((impact.TileX * 19349663) ^ (impact.TileY * 83492791)));
        MapPropKind kind = impact.Previous.Type;
        _feedback.Debris.SpawnCells(PropFellingPresenter.GroundOf(impact.Previous), 3 + (int)(seed % 3U), _colors.Of(kind, 0), _colors.Of(kind, 1),
            PropStrikeMotion.CrownDelaySeconds, seed, height: -impact.Previous.CanopyOffsetY);
    }

    private static PropImpactEvent BuiltOf(in PropImpactEvent impact, StructureCatalog? structures) =>
        structures is not null && impact.Structure != StructureKind.None && structures.TryGet(impact.Structure, out StructureDefinition definition)
            ? impact with { Material = definition.Material }
            : impact;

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

    internal static long Key(int tileX, int tileY) => ((long)tileX << 32) | (uint)tileY;
}

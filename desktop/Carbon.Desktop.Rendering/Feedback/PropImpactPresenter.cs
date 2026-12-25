// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Desktop.Abstractions.Audio;
using Carbon.Desktop.Abstractions.Events;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Abstractions.World.Combat;
using Carbon.Desktop.VectorArt.Animation.Poses;
using Carbon.Maps.Props;

namespace Carbon.Desktop.Rendering.Feedback;

/// <summary>
/// Shows the blows on trees, rocks and walls. The hero's own blow is the first change in a running swing that lies within
/// the tool's reach and within 60 degrees of the aim; it waits until the swing reaches its contact picture, and then lean,
/// flash, chips, number and sound start in one frame and the swing holds. Blows of others are shown as they arrive.
/// </summary>
internal sealed class PropImpactPresenter(CombatFeedbackTracker feedback, ImpactPresenter swing)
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

    private readonly ContactQueue<PropImpactEvent> _own = new();
    private readonly List<PropImpactEvent> _drained = new(16);
    private readonly Dictionary<long, PropHitState> _hits = new(32);
    private readonly List<long> _expired = new(16);
    private bool _running;
    private bool _claimed;
    private float _remaining;
    private ActionAnimationKind _kind;
    private byte _combo;

    /// <summary>Gets or sets the audio sink told about every blow as it is shown (ADR-057), or <see langword="null"/>.</summary>
    public IWorldSoundSink? SoundSink { get; set; }

    /// <summary>Drains this frame's blows, shows those that reached contact and ages the marks of earlier ones.</summary>
    public void Update(IWorldReadModel combat, IWorldTerrainView terrain, float dt, float animTime)
    {
        ArgumentNullException.ThrowIfNull(combat);
        ArgumentNullException.ThrowIfNull(terrain);

        this.Age(dt);
        this.FollowSwing(combat);
        _drained.Clear();
        combat.DrainPropImpactEvents(_drained);
        ActionState action = combat.CurrentAction;
        for (int i = 0; i < _drained.Count; i++)
        {
            PropImpactEvent impact = _drained[i];
            if (this.Claims(in impact, combat, terrain))
            {
                _own.Add(in impact, ContactQueue<PropImpactEvent>.SecondsUntilContact(in action, ownBlow: true));
            }
            else
            {
                this.Show(in impact, own: false, combat, animTime);
            }
        }

        _own.Advance(dt);
        while (_own.TryTakeDue(out PropImpactEvent due))
        {
            this.Show(in due, own: true, combat, animTime);
        }
    }

    /// <summary>Gets whether the tile at (<paramref name="tileX"/>, <paramref name="tileY"/>) was just struck.</summary>
    public bool TryGetHit(int tileX, int tileY, out PropHitState state) => _hits.TryGetValue(Key(tileX, tileY), out state);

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

    private void Show(in PropImpactEvent impact, bool own, IWorldCombatView combat, float animTime)
    {
        _hits[Key(impact.TileX, impact.TileY)] = new PropHitState(ShakeSeconds, impact.IsDestroyed ? 0f : BarSeconds);
        feedback.Debris.SpawnImpactDebris(in impact, animTime);
        this.SoundSink?.OnPropImpact(in impact, own);
        if (impact.Category != PropCategory.Structure && !impact.WasTierBlocked && impact.DamageDealt > 0.5f)
        {
            CombatFeedbackEvent number = new(impact.WorldPosition, impact.DamageDealt, IsCritical: false, IsHeal: false);
            feedback.Texts.Add(in number, CombatTextFeed.ColorFor(in number));
        }

        if (!own || impact.WasTierBlocked)
        {
            return;
        }

        // The hero's own chop or strike also throws splinters or chips along the swing.
        feedback.Debris.SpawnStrikeBurst(
            impact.WorldPosition + new Vector2(0f, -6f),
            combat.LastAttackDirection,
            impact.Category == PropCategory.Mineral ? ImpactMaterial.Stone : ImpactMaterial.Wood,
            impact.IsDestroyed ? 1.4f : 1f);
        ActionState action = combat.CurrentAction;
        swing.HoldSwing(in action, impact.IsDestroyed ? LastHoldSeconds : HoldSeconds);
    }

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
                _hits[kvp.Key] = new PropHitState(shake, bar);
            }
        }

        for (int i = 0; i < _expired.Count; i++)
        {
            _ = _hits.Remove(_expired[i]);
        }
    }

    private static long Key(int tileX, int tileY) => ((long)tileX << 32) | (uint)tileY;
}

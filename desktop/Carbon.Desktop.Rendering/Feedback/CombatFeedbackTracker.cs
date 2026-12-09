// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Contracts.Entities;
using Carbon.Desktop.Abstractions.Events;
using Carbon.Desktop.Abstractions.StatusEffects;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Maps.Props;
using Carbon.Desktop.Abstractions.Audio;

namespace Carbon.Desktop.Rendering.Feedback;

/// <summary>
/// Manages transient combat &amp; gathering feedback: prop shake timers, floating combat numbers,
/// smooth delayed HP ghost-damage trails, active target lock, and composed debris bursts (<see cref="DebrisParticleEmitter"/>) (SRP).
/// </summary>
public sealed class CombatFeedbackTracker : IImpactParticleSink
{
    /// <summary>Shards a broken item throws before its enhancement bonus (ADR-035).</summary>
    internal const int ItemBreakShardCount = DebrisParticleEmitter.ItemBreakShardCount;

    private readonly List<CombatFeedbackEvent> _combatScratch = new(16);
    private readonly List<PropImpactEvent> _propImpactScratch = new(16);
    private readonly List<ItemBreakEvent> _itemBreakScratch = new(4);
    private readonly List<FloatingCombatText> _floatingTexts = new(32);
    private readonly Dictionary<long, PropHitState> _propHits = new(32);
    private readonly List<long> _expiredPropHits = new(16);
    private readonly Dictionary<ulong, float> _entityGhostRatios = new(64);
    private readonly List<ulong> _ghostRemoveScratch = new(16);
    private readonly DebrisParticleEmitter _debris = new();
    private readonly StatusLevelLabels _levels = new();
    private readonly VitalsDisplayState _vitals = new();
    private ulong _engagedTargetId;
    private float _engagedTargetTimer;

    /// <summary>Gets active floating combat text items for screen-space rendering.</summary>
    internal IReadOnlyList<FloatingCombatText> FloatingTexts => _floatingTexts;

    /// <summary>Gets how many debris and shatter particles are alive (tests and diagnostics).</summary>
    internal int LiveParticleCount => _debris.LiveParticleCount;

    /// <summary>Gets the smoothed ghost-damage HP ratio (<c>[0..1]</c>) for the local player.</summary>
    public float LocalGhostHpRatio => _vitals.HpGhost;

    /// <summary>Gets the eased vitals meter fills and ghost trails, stepped once per frame in <see cref="Update"/>.</summary>
    internal VitalsDisplayState Vitals => _vitals;

    /// <summary>Gets or sets the audio sink told about prop impacts and item breaks (ADR-057), or <see langword="null"/>.</summary>
    public IWorldSoundSink? SoundSink { get; set; }

    /// <summary>Drains feedback events from <paramref name="combat"/> and advances particles, timers, and ghost HP trails.</summary>
    public void Update(IWorldReadModel combat, IWorldTerrainView terrain, float frameDt, float animTime, Vector2? aimedWorldPos)
    {
        ArgumentNullException.ThrowIfNull(combat);
        ArgumentNullException.ThrowIfNull(terrain);

        if (_engagedTargetTimer > 0f)
        {
            _engagedTargetTimer = MathF.Max(0f, _engagedTargetTimer - frameDt);
        }

        _vitals.Step(VitalsRatios.From(combat), frameDt);

        _propImpactScratch.Clear();
        combat.DrainPropImpactEvents(_propImpactScratch);
        for (int i = 0; i < _propImpactScratch.Count; i++)
        {
            PropImpactEvent impact = _propImpactScratch[i];
            long key = PackTileKey(impact.TileX, impact.TileY);
            _propHits[key] = new PropHitState(ShakeTimer: 0.26f, BarTimer: impact.IsDestroyed ? 0f : 3.5f);
            _debris.SpawnImpactDebris(in impact, animTime);
            bool localStrike = IsLocalStrike(combat, terrain, impact.TileX, impact.TileY);
            this.SoundSink?.OnPropImpact(in impact, localStrike);
            if (!impact.WasTierBlocked && localStrike)
            {
                // The local hero's own chop or strike also throws splinters or chips along the swing.
                _debris.SpawnStrikeBurst(
                    impact.WorldPosition + new Vector2(0f, -6f),
                    combat.LastAttackDirection,
                    impact.Category == PropCategory.Mineral ? ImpactMaterial.Stone : ImpactMaterial.Wood,
                    impact.IsDestroyed ? 1.4f : 1f);
            }
        }

        _itemBreakScratch.Clear();
        combat.DrainItemBreakEvents(_itemBreakScratch);
        for (int i = 0; i < _itemBreakScratch.Count; i++)
        {
            _debris.SpawnItemBreakShatter(_itemBreakScratch[i], animTime);
            this.SoundSink?.OnItemBreak(_itemBreakScratch[i]);
        }

        if (_propHits.Count > 0)
        {
            _expiredPropHits.Clear();
            foreach (KeyValuePair<long, PropHitState> kvp in _propHits)
            {
                float nextShake = MathF.Max(0f, kvp.Value.ShakeTimer - frameDt);
                float nextBar = MathF.Max(0f, kvp.Value.BarTimer - frameDt);
                if (nextShake <= 0f && nextBar <= 0f)
                {
                    _expiredPropHits.Add(kvp.Key);
                }
                else
                {
                    _propHits[kvp.Key] = new PropHitState(nextShake, nextBar);
                }
            }

            for (int i = 0; i < _expiredPropHits.Count; i++)
            {
                _ = _propHits.Remove(_expiredPropHits[i]);
            }
        }

        _debris.Update(frameDt);

        _combatScratch.Clear();
        combat.DrainCombatEvents(_combatScratch);
        int recentXpCount = 0;
        for (int i = 0; i < _floatingTexts.Count; i++)
        {
            if (_floatingTexts[i].RemainingSeconds > 0.65f &&
                _floatingTexts[i].Color.Equals(UiPalette.CombatXp))
            {
                recentXpCount++;
            }
        }

        for (int i = 0; i < _combatScratch.Count; i++)
        {
            CombatFeedbackEvent ev = _combatScratch[i];
            string text = ComposeText(ev, _levels);
            ColorRgba color = ev.StatusEffectId != 0 && !ev.IsHeal
                ? StatusEffectTints.ForEffect(combat.StatusEffectDefinitions, ev.StatusEffectId)
                : ColorFor(in ev);
            float scale = ev.IsCritical || ev.IsHeal ? 1.25f : ev.StatusEffectId != 0 ? 0.9f : 1.0f;
            float yOffset = ev.IsCritical ? -38f : -34f;
            float xOffset = 0f;
            if (color.Equals(UiPalette.CombatXp))
            {
                int slot = recentXpCount % 4;
                xOffset = slot == 0 ? 0f : (slot % 2 == 1 ? 14f : -12f);
                yOffset -= slot * 12f;
                recentXpCount++;
            }

            _floatingTexts.Add(new FloatingCombatText(ev.WorldPosition + new Vector2(xOffset, yOffset), text, color, scale, 0.95f));
        }

        for (int i = _floatingTexts.Count - 1; i >= 0; i--)
        {
            FloatingCombatText ft = _floatingTexts[i];
            float nextLife = ft.RemainingSeconds - frameDt;
            if (nextLife <= 0f)
            {
                _floatingTexts.RemoveAt(i);
            }
            else
            {
                _floatingTexts[i] = ft with
                {
                    Position = ft.Position + new Vector2(0f, -26f * frameDt),
                    RemainingSeconds = nextLife,
                };
            }
        }

        this.UpdateRemoteGhostRatios(terrain.RemoteEntities, frameDt, aimedWorldPos);
    }

    /// <summary>
    /// The colour of a floating combat number or label that is not a status effect pulse: experience, word labels, heals,
    /// critical hits and plain damage, from the <see cref="UiPalette"/> combat tokens.
    /// </summary>
    internal static ColorRgba ColorFor(in CombatFeedbackEvent ev)
    {
        bool isXpPopup = ev.IsExperience ||
                         (ev.Label is not null && ev.Label.StartsWith('+') && ev.Label.EndsWith(" XP", StringComparison.Ordinal));
        return isXpPopup ? UiPalette.CombatXp
            : ev.Label is not null && !ev.IsHeal ? UiPalette.CombatLabel
            : ev.IsHeal ? UiPalette.CombatHeal
            : ev.IsCritical ? UiPalette.CombatCritical
            : UiPalette.CombatDamage;
    }

    /// <summary>
    /// The floating text of a combat event: its label, or the signed amount. A pulse from a status effect of level II or
    /// higher adds the level numeral ("-3 II"), so a stronger poison reads as stronger (ADR-036 D4).
    /// </summary>
    internal static string ComposeText(in CombatFeedbackEvent ev, StatusLevelLabels levels)
    {
        if (ev.Label is not null)
        {
            return ev.Label;
        }

        int amount = (int)MathF.Ceiling(ev.Amount);
        string text = ev.IsCritical ? $"-{amount}!" : ev.IsHeal ? $"+{amount}" : $"-{amount}";
        return ev.StatusEffectId != 0 && ev.StatusEffectLevel > 1 ? $"{text} {levels.Numeral(ev.StatusEffectLevel)}" : text;
    }

    /// <summary>Gets whether the tile at (<paramref name="tileX"/>, <paramref name="tileY"/>) has an active shake or bar timer.</summary>
    internal bool TryGetPropHit(int tileX, int tileY, out PropHitState state) =>
        _propHits.TryGetValue(PackTileKey(tileX, tileY), out state);

    /// <summary>Gets the smoothed ghost-damage HP ratio (<c>[0..1]</c>) for a remote entity.</summary>
    public float GetEntityGhostRatio(ulong networkId, float currentHealth, float maxHealth)
    {
        float actual = maxHealth > 0f ? Math.Clamp(currentHealth / maxHealth, 0f, 1f) : 1f;
        return _entityGhostRatios.TryGetValue(networkId, out float ghost) ? MathF.Max(ghost, actual) : actual;
    }

    /// <summary>
    /// Resolves the hovered monster/NPC (within <c>56</c> world units of <paramref name="aimedWorldPos"/>)
    /// or most recently damaged/attacking monster within <c>360</c> world units for the Target Unit Frame.
    /// </summary>
    public bool TryResolveTargetEntity(
        IWorldCombatView combat,
        IWorldTerrainView terrain,
        Vector2? aimedWorldPos,
        out RemoteEntityView target,
        out float ghostRatio)
    {
        ArgumentNullException.ThrowIfNull(combat);
        ArgumentNullException.ThrowIfNull(terrain);

        IReadOnlyList<RemoteEntityView> remotes = terrain.RemoteEntities;
        Vector2 playerPos = terrain.LocalPlayerInterpolatedPosition;

        if (combat.LockedTargetNetworkId != 0UL)
        {
            for (int i = 0; i < remotes.Count; i++)
            {
                RemoteEntityView r = remotes[i];
                if (r.NetworkId == combat.LockedTargetNetworkId && r.CurrentHealth > 0f)
                {
                    target = r;
                    ghostRatio = this.GetEntityGhostRatio(target.NetworkId, target.CurrentHealth, target.MaxHealth);
                    return true;
                }
            }
        }

        if (aimedWorldPos.HasValue)
        {
            float bestDistSq = 56f * 56f;
            int bestIdx = -1;
            for (int i = 0; i < remotes.Count; i++)
            {
                RemoteEntityView r = remotes[i];
                if (r.Kind is not (EntityKind.Monster or EntityKind.Npc))
                {
                    continue;
                }

                float dSq = Vector2.DistanceSquared(r.Position, aimedWorldPos.Value);
                if (dSq < bestDistSq)
                {
                    bestDistSq = dSq;
                    bestIdx = i;
                }
            }

            if (bestIdx >= 0)
            {
                target = remotes[bestIdx];
                ghostRatio = this.GetEntityGhostRatio(target.NetworkId, target.CurrentHealth, target.MaxHealth);
                return true;
            }
        }

        if (_engagedTargetTimer > 0f && _engagedTargetId != 0UL)
        {
            const float maxLockDistSq = 360f * 360f;
            for (int i = 0; i < remotes.Count; i++)
            {
                RemoteEntityView r = remotes[i];
                if (r.NetworkId == _engagedTargetId && Vector2.DistanceSquared(playerPos, r.Position) <= maxLockDistSq)
                {
                    target = r;
                    ghostRatio = this.GetEntityGhostRatio(target.NetworkId, target.CurrentHealth, target.MaxHealth);
                    return true;
                }
            }
        }

        target = default;
        ghostRatio = 0f;
        return false;
    }

    /// <inheritdoc/>
    public void SpawnStrikeBurst(Vector2 position, Vector2 direction, ImpactMaterial material, float intensity) =>
        _debris.SpawnStrikeBurst(position, direction, material, intensity);

    /// <summary>Draws active debris particles onto <paramref name="batch"/> in world space.</summary>
    public void DrawDebrisParticles(GeometryBatch batch)
    {
        ArgumentNullException.ThrowIfNull(batch);
        _debris.Draw(batch);
    }

    /// <summary>
    /// Throws the shatter shards of a broken item at the player (ADR-035): steel and splinter shards burst upward and
    /// fall, with a few bright sparks; an enhanced item throws more. Allocation-free (ring buffer).
    /// </summary>
    public void SpawnItemBreakShatter(in ItemBreakEvent broke, float animTime) =>
        _debris.SpawnItemBreakShatter(in broke, animTime);

    private void UpdateRemoteGhostRatios(IReadOnlyList<RemoteEntityView> remotes, float frameDt, Vector2? aimedWorldPos)
    {
        for (int i = 0; i < remotes.Count; i++)
        {
            RemoteEntityView r = remotes[i];
            float actual = r.MaxHealth > 0f ? Math.Clamp(r.CurrentHealth / r.MaxHealth, 0f, 1f) : 1f;
            if (!_entityGhostRatios.TryGetValue(r.NetworkId, out float ghost))
            {
                _entityGhostRatios[r.NetworkId] = actual;
            }
            else
            {
                if (actual < ghost - 0.005f || r.AttackAnimRemaining > 0.1f)
                {
                    if (r.Kind == EntityKind.Monster)
                    {
                        _engagedTargetId = r.NetworkId;
                        _engagedTargetTimer = 6.0f;
                    }
                }

                _entityGhostRatios[r.NetworkId] = MeterSmoothing.StepGhostRatio(ghost, actual, frameDt);
            }

            if (aimedWorldPos.HasValue && r.Kind == EntityKind.Monster && Vector2.DistanceSquared(r.Position, aimedWorldPos.Value) < 42f * 42f)
            {
                _engagedTargetId = r.NetworkId;
                _engagedTargetTimer = 6.0f;
            }
        }

        if (_entityGhostRatios.Count > remotes.Count + 16)
        {
            _ghostRemoveScratch.Clear();
            foreach (KeyValuePair<ulong, float> kvp in _entityGhostRatios)
            {
                bool found = false;
                for (int i = 0; i < remotes.Count; i++)
                {
                    if (remotes[i].NetworkId == kvp.Key)
                    {
                        found = true;
                        break;
                    }
                }

                if (!found)
                {
                    _ghostRemoveScratch.Add(kvp.Key);
                }
            }

            for (int i = 0; i < _ghostRemoveScratch.Count; i++)
            {
                _ = _entityGhostRatios.Remove(_ghostRemoveScratch[i]);
            }
        }
    }

    // The local hero's own swing hit this prop: they are swinging and the tile is within the server's tool reach.
    private static bool IsLocalStrike(IWorldCombatView combat, IWorldTerrainView terrain, int tileX, int tileY) =>
        (combat.CurrentAction.IsActive || combat.AttackSwingTimer > 0f) &&
        ToolReach.IsWithin(terrain.LocalPlayerInterpolatedPosition, tileX, tileY, terrain.ChunkWorld.TileSize);

    private static long PackTileKey(int tileX, int tileY) => ((long)tileX << 32) | (uint)tileY;
}

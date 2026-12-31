// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Contracts.Entities.Presence;
using Carbon.Desktop.Abstractions.Audio;
using Carbon.Desktop.Abstractions.Events;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Abstractions.World.Views;
using Carbon.Desktop.Rendering.Effects;
using Carbon.Desktop.Rendering.Feedback.NumbersAndImpacts;
using Carbon.Desktop.VectorArt.Compiled.Rigs;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Rendering.Feedback;

/// <summary>
/// Manages transient combat feedback: floating combat numbers, smooth delayed HP ghost-damage trails, active target lock,
/// item-break shatter and composed debris bursts (<see cref="DebrisParticleEmitter"/>) (SRP).
/// </summary>
public sealed class CombatFeedbackTracker : IImpactParticleSink
{
    /// <summary>Shards a broken item throws before its enhancement bonus (ADR-035).</summary>
    internal const int ItemBreakShardCount = DebrisParticleEmitter.ItemBreakShardCount;

    private readonly List<CombatFeedbackEvent> _combatScratch = new(16);
    private readonly List<ItemBreakEvent> _itemBreakScratch = new(4);
    private readonly CombatTextFeed _texts = new();
    private readonly Dictionary<ulong, float> _entityGhostRatios = new(64);
    private readonly List<ulong> _ghostRemoveScratch = new(16);
    private readonly DebrisParticleEmitter _debris = new();
    private readonly PotionLeaves _leaves = new();
    private readonly VitalsDisplayState _vitals = new();
    private readonly FightMemory _fight = new();
    private ulong _engagedTargetId;
    private float _engagedTargetTimer;

    /// <summary>Gets the floating combat texts for screen-space rendering.</summary>
    internal CombatTextFeed Texts => _texts;

    /// <summary>Gets the chips and sparks, shared with what throws them.</summary>
    internal DebrisParticleEmitter Debris => _debris;

    /// <summary>Gets where the pointer aimed at in the last update, so the plates know what is hovered.</summary>
    internal Vector2? AimedWorldPosition { get; private set; }

    /// <summary>Gets how many debris and shatter particles are alive (tests and diagnostics).</summary>
    internal int LiveParticleCount => _debris.LiveParticleCount;

    /// <summary>Gets the eased vitals meter fills and ghost trails, stepped once per frame in <see cref="Update"/>.</summary>
    internal VitalsDisplayState Vitals => _vitals;

    /// <summary>Gets or sets the audio sink told about item breaks (ADR-057), or <see langword="null"/>.</summary>
    public IWorldSoundSink? SoundSink { get; set; }

    /// <summary>Drops what was shown over the world left; the hero's own meters keep easing.</summary>
    public void Forget()
    {
        _texts.Forget();
        _debris.Forget();
        _leaves.Forget();
        _entityGhostRatios.Clear();
        _engagedTargetId = 0UL;
        _engagedTargetTimer = 0f;
        _fight.Forget();
        this.AimedWorldPosition = null;
    }

    /// <summary>Drains feedback events from <paramref name="combat"/> and advances particles, timers, and ghost HP trails.</summary>
    public void Update(IWorldCombatView combat, IWorldTerrainView terrain, ICombatEventFeed events, float frameDt, float animTime, Vector2? aimedWorldPos)
    {
        ArgumentNullException.ThrowIfNull(combat);
        ArgumentNullException.ThrowIfNull(terrain);
        ArgumentNullException.ThrowIfNull(events);

        this.AimedWorldPosition = aimedWorldPos;
        if (_engagedTargetTimer > 0f)
        {
            _engagedTargetTimer = MathF.Max(0f, _engagedTargetTimer - frameDt);
        }

        _vitals.Step(VitalsRatios.From(combat), frameDt);

        _itemBreakScratch.Clear();
        events.DrainItemBreakEvents(_itemBreakScratch);
        for (int i = 0; i < _itemBreakScratch.Count; i++)
        {
            _debris.SpawnItemBreakShatter(_itemBreakScratch[i], animTime);
            this.SoundSink?.OnItemBreak(_itemBreakScratch[i]);
        }

        _debris.Update(frameDt);
        _leaves.Update(frameDt);

        _fight.Step(frameDt);
        _combatScratch.Clear();
        events.DrainCombatEvents(_combatScratch);
        _texts.Update(frameDt);
        for (int i = 0; i < _combatScratch.Count; i++)
        {
            CombatFeedbackEvent ev = _combatScratch[i];
            ColorRgba color = ev.StatusEffectId != 0 && !ev.IsHeal
                ? StatusEffectTints.ForEffect(combat.StatusEffectDefinitions, ev.StatusEffectId)
                : CombatTextFeed.ColorFor(in ev);
            _texts.Add(in ev, color);
            _fight.Note(in ev, terrain.RemoteEntities);
            _leaves.Note(in ev, combat.Pose.Action, terrain.RemoteEntities);
        }

        this.UpdateRemoteGhostRatios(terrain.RemoteEntities, frameDt, aimedWorldPos);
    }

    /// <summary>
    /// Gets whether the hero is in a fight: a monster is locked, or a blow was given to or taken from one a moment ago. The
    /// pointer over a monster is no fight.
    /// </summary>
    internal bool InFight(IWorldTerrainView terrain, IWorldCombatView combat) => _fight.Holds(combat.LockedTargetNetworkId, terrain.RemoteEntities);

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

        if (TryResolveHovered(terrain, aimedWorldPos, out target))
        {
            ghostRatio = this.GetEntityGhostRatio(target.NetworkId, target.CurrentHealth, target.MaxHealth);
            return true;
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

    /// <summary>Gets the monster or villager under the pointer: the nearest within <c>56</c> world units of it.</summary>
    internal static bool TryResolveHovered(IWorldTerrainView terrain, Vector2? aimedWorldPos, out RemoteEntityView hovered)
    {
        hovered = default;
        if (!aimedWorldPos.HasValue)
        {
            return false;
        }

        IReadOnlyList<RemoteEntityView> remotes = terrain.RemoteEntities;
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

        if (bestIdx < 0)
        {
            return false;
        }

        hovered = remotes[bestIdx];
        return true;
    }

    /// <inheritdoc/>
    public void SpawnStrikeBurst(Vector2 position, Vector2 direction, ImpactMaterial material, float intensity, bool reducedFlashes = false) =>
        _debris.SpawnStrikeBurst(position, direction, material, intensity, reducedFlashes);

    /// <summary>Draws active debris particles onto <paramref name="batch"/> in world space.</summary>
    public void DrawDebrisParticles(GeometryBatch batch)
    {
        ArgumentNullException.ThrowIfNull(batch);
        _debris.Draw(batch);
    }

    /// <summary>Draws the leaves rising by whoever drank a heal.</summary>
    public void DrawLeaves(GeometryBatch batch, IWorldTerrainView terrain)
    {
        ArgumentNullException.ThrowIfNull(batch);
        _leaves.Draw(batch, terrain);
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
}

// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using System.Runtime.InteropServices;
using Carbon.Desktop.Abstractions.Events;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Abstractions.World.Combat;
using Carbon.Desktop.Abstractions.Audio;
using Carbon.Desktop.VectorArt.Animation.Poses;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.Feedback;

/// <summary>
/// Presents confirmed hits (docs/art/combat-animation.md §3.4). A hit the local hero dealt waits until the swing reaches its
/// impact pose: on LAN the server's <c>CombatHit</c> arrives while the hero is still winding up. Then it plays a hit-stop on
/// the swing, a white flash on the target, trauma for the camera shake and a burst of particles. Hits on the local hero
/// shake at once. Fixed-size state only:
/// nothing allocates per frame. Others' hits on a monster throw a small burst only, and a killed monster leaves a stain.
/// </summary>
public sealed class ImpactPresenter
{
    /// <summary>Most hits waiting for contact at once.</summary>
    public const int MaxPending = 8;

    /// <summary>Most targets flashing at once.</summary>
    public const int MaxFlashes = 16;

    /// <summary>Seconds a presented target flash lasts (held at full through the hit-stop, then fading).</summary>
    public const float FlashSeconds = 0.12f;

    /// <summary>Most bursts for others' hits thrown in one frame.</summary>
    public const int MaxOtherBursts = 8;

    /// <summary>Size of the burst for another's hit, against the own hit's.</summary>
    public const float OtherBurstScale = 0.5f;

    /// <summary>Size of a killing hit's burst, against a plain hit's.</summary>
    public const float KillBurstScale = 1.6f;

    /// <summary>World units a critical hit pushes the camera along the swing.</summary>
    public const float StrongPush = 4f;

    /// <summary>World units a kill pushes the camera along the swing.</summary>
    public const float KillPush = 6f;

    private readonly ImpactStains _stains = new();
    private int _otherBursts;
    private readonly PendingImpact[] _pending = new PendingImpact[MaxPending];
    private readonly TargetFlash[] _flashes = new TargetFlash[MaxFlashes];
    private readonly List<StrikeImpactEvent> _scratch = new(16);
    private TraumaShake _shake;
    private HitStop _hitStop;
    private float _hitStopRemaining;

    /// <summary>Gets the current camera trauma (tests and diagnostics).</summary>
    internal float Trauma => _shake.Trauma;

    /// <summary>Gets or sets the audio sink told about every strike at contact (ADR-057), or <see langword="null"/>.</summary>
    public IWorldSoundSink? SoundSink { get; set; }

    /// <summary>Gets or sets who says which hits landed on a monster; without it every defender is plain flesh.</summary>
    public IImpactTargets? Targets { get; set; }

    /// <summary>Gets or sets the part of the world on screen, or <see langword="null"/> for all of it.</summary>
    public RectangleF? ViewBounds { get; set; }

    /// <summary>Gets or sets whether allies' bursts and kill stains are shown (off on the Low preset).</summary>
    public bool AlliesAndStains { get; set; } = true;

    /// <summary>Gets the stains on the ground.</summary>
    internal ImpactStains Stains => _stains;

    /// <summary>Adds camera trauma from something that is not a strike (a lightning strike nearby).</summary>
    /// <param name="amount">Trauma to add.</param>
    public void AddTrauma(float amount) => _shake.Add(amount);

    /// <summary>Gets whether a hit-stop is holding the local swing right now.</summary>
    public bool IsFrozen => _hitStopRemaining > 0f;

    /// <summary>
    /// Drains new hits from <paramref name="world"/>, presents those that reached contact, and advances flashes, shake and
    /// hit-stop. Reads the world only: it cannot delay input or the simulation.
    /// </summary>
    /// <param name="world">Combat read model.</param>
    /// <param name="dt">Frame seconds.</param>
    /// <param name="options">Impact settings.</param>
    /// <param name="particles">Particle sink for impact bursts, or <see langword="null"/>.</param>
    public void Update(IWorldReadModel world, float dt, ImpactFeelOptions options, IImpactParticleSink? particles = null)
    {
        ArgumentNullException.ThrowIfNull(world);
        _scratch.Clear();
        world.DrainStrikeImpactEvents(_scratch);
        this.Step(world.CurrentAction, world.LastAttackDirection, CollectionsMarshal.AsSpan(_scratch), dt, options, particles);
    }

    /// <summary>
    /// Advances the presentation by <paramref name="dt"/> with <paramref name="newHits"/> just confirmed. It takes the
    /// local swing by value: nothing here can reach the session, input or the simulation.
    /// </summary>
    /// <param name="action">The session's local action this frame.</param>
    /// <param name="swingDirection">Direction of the local swing.</param>
    /// <param name="newHits">Hits confirmed since the last step.</param>
    /// <param name="dt">Frame seconds.</param>
    /// <param name="options">Impact settings.</param>
    /// <param name="particles">Particle sink for impact bursts, or <see langword="null"/>.</param>
    public void Step(in ActionState action, Vector2 swingDirection, ReadOnlySpan<StrikeImpactEvent> newHits, float dt, ImpactFeelOptions options, IImpactParticleSink? particles = null)
    {
        _otherBursts = 0;
        if (!this.AlliesAndStains)
        {
            _stains.Clear();
        }

        _stains.Update(dt);
        for (int i = 0; i < newHits.Length; i++)
        {
            ref readonly StrikeImpactEvent hit = ref newHits[i];
            ImpactTarget target = default;
            bool monster = this.Targets is not null && this.Targets.TryResolve(in hit, out target);
            if (!hit.IsLocalAttacker && !hit.IsLocalVictim)
            {
                this.SoundSink?.OnStrikeContact(in hit);
                if (monster)
                {
                    this.PresentOther(in hit, in target, options, particles);
                }

                continue;
            }

            this.Enqueue(in hit, SecondsUntilContact(in action, hit.IsLocalAttacker), monster, target.Material);
        }

        for (int i = 0; i < MaxPending; i++)
        {
            ref PendingImpact pending = ref _pending[i];
            if (!pending.Active)
            {
                continue;
            }

            pending.Delay -= dt;
            if (pending.Delay <= 0f)
            {
                pending.Active = false;
                this.Present(in pending, in action, swingDirection, options, particles);
            }
        }

        for (int i = 0; i < MaxFlashes; i++)
        {
            ref TargetFlash flash = ref _flashes[i];
            if (flash.Remaining > 0f)
            {
                flash.Remaining = MathF.Max(0f, flash.Remaining - (_hitStopRemaining > 0f ? 0f : dt));
            }
        }

        _hitStopRemaining = MathF.Max(0f, _hitStopRemaining - dt);
        _shake.Update(dt);
        if (!options.ScreenShake)
        {
            _shake.Reset();
        }
    }

    /// <summary>Gets the clip time to display for the local swing, including any hit-stop.</summary>
    /// <param name="action">The local action.</param>
    /// <returns>Displayed normalized progress.</returns>
    public float DisplayedProgress(in ActionState action) => _hitStop.Displayed(in action);

    /// <summary>Gets the presented flash strength (0..1) of <paramref name="networkId"/>.</summary>
    /// <param name="networkId">Target network id.</param>
    /// <returns>Flash strength.</returns>
    public float FlashFor(ulong networkId)
    {
        for (int i = 0; i < MaxFlashes; i++)
        {
            if (_flashes[i].NetworkId == networkId && _flashes[i].Remaining > 0f)
            {
                return Math.Clamp(_flashes[i].Remaining / FlashSeconds, 0f, 1f);
            }
        }

        return 0f;
    }

    /// <summary>Gets the camera offset for this frame (zero when screen shake is off).</summary>
    /// <param name="options">Impact settings.</param>
    /// <returns>World-unit offset.</returns>
    public Vector2 CameraOffset(ImpactFeelOptions options) => _shake.Offset(options.ScreenShake);

    /// <summary>Gets the seconds until the local swing reaches its impact pose (0 when not the local hero's hit or already past).</summary>
    /// <param name="action">The local action.</param>
    /// <param name="localAttacker">Whether the local hero dealt the hit.</param>
    /// <returns>Seconds to hold the hit's feedback.</returns>
    internal static float SecondsUntilContact(in ActionState action, bool localAttacker)
    {
        HeroAttackTiming timing = HeroAttackTiming.For(HeroAttackTiming.StyleOf(action.Kind, action.ComboStep));
        if (!localAttacker || !action.IsActive || timing.Total <= 0f)
        {
            return 0f;
        }

        float wait = (HeroAttackPose.ImpactFraction(in timing) - action.Progress) * action.DurationSeconds;
        return Math.Clamp(wait, 0f, HeroAttackTiming.MaxAnticipationSeconds);
    }

    // Another's hit on a monster: particles only, at half size, on screen and a few a frame.
    private void PresentOther(in StrikeImpactEvent hit, in ImpactTarget target, ImpactFeelOptions options, IImpactParticleSink? particles)
    {
        if (!this.AlliesAndStains)
        {
            return;
        }

        if (hit.IsKilled)
        {
            _stains.Add(hit.WorldPosition, target.Material);
        }

        if (particles is null || _otherBursts >= MaxOtherBursts || !this.IsOnScreen(hit.WorldPosition))
        {
            return;
        }

        _otherBursts++;
        float intensity = OtherBurstScale * (hit.IsKilled ? KillBurstScale : 1f);
        particles.SpawnStrikeBurst(hit.WorldPosition, target.Away, target.Material, intensity, options.ReduceFlashes);
    }

    private bool IsOnScreen(Vector2 position) =>
        this.ViewBounds is not RectangleF view ||
        (position.X >= view.X && position.X <= view.X + view.Width && position.Y >= view.Y && position.Y <= view.Y + view.Height);

    private void Enqueue(in StrikeImpactEvent hit, float delay, bool monster, ImpactMaterial material)
    {
        int slot = 0;
        float soonest = float.MaxValue;
        for (int i = 0; i < MaxPending; i++)
        {
            if (!_pending[i].Active)
            {
                slot = i;
                break;
            }

            // Full: replace the hit that is due soonest (it would present within a frame anyway).
            if (_pending[i].Delay < soonest)
            {
                soonest = _pending[i].Delay;
                slot = i;
            }
        }

        _pending[slot] = new PendingImpact { Active = true, Delay = delay, Hit = hit, IsMonster = monster, Material = material };
    }

    private void Present(in PendingImpact pending, in ActionState action, Vector2 swingDirection, ImpactFeelOptions options, IImpactParticleSink? particles)
    {
        StrikeImpactEvent hit = pending.Hit;
        this.SoundSink?.OnStrikeContact(in hit);
        float share = hit.DefenderMaxHealth > 0f ? Math.Clamp(hit.Damage / hit.DefenderMaxHealth, 0f, 1f) : 0.1f;
        if (hit.IsLocalAttacker)
        {
            float freeze = HitStop.SecondsFor(hit.Damage, hit.DefenderMaxHealth);
            HeroAttackTiming timing = HeroAttackTiming.For(HeroAttackTiming.StyleOf(action.Kind, action.ComboStep));
            if (timing.Total > 0f)
            {
                _hitStop.Arm(in action, HeroAttackPose.ImpactFraction(in timing), freeze);
                _hitStopRemaining = freeze;
            }

            this.Flash(hit.DefenderNetworkId, FlashSeconds);
            _shake.Add(0.22f + (share * 0.9f) + (hit.IsCritical ? 0.15f : 0f) + (hit.IsKilled ? 0.1f : 0f));
            if (!options.ReduceMotion && (hit.IsKilled || hit.IsCritical))
            {
                _shake.Push(swingDirection, hit.IsKilled ? KillPush : StrongPush);
            }

            float intensity = hit.IsKilled ? KillBurstScale : hit.IsCritical ? 1.4f : 1f;
            particles?.SpawnStrikeBurst(hit.WorldPosition, swingDirection, pending.Material, intensity, options.ReduceFlashes);
            if (hit.IsKilled && pending.IsMonster && this.AlliesAndStains)
            {
                _stains.Add(hit.WorldPosition, pending.Material);
            }
        }
        else if (hit.IsLocalVictim)
        {
            _shake.Add(0.3f + (share * 1.2f));
        }
    }

    private void Flash(ulong networkId, float seconds)
    {
        int slot = 0;
        float lowest = float.MaxValue;
        for (int i = 0; i < MaxFlashes; i++)
        {
            if (_flashes[i].NetworkId == networkId || _flashes[i].Remaining <= 0f)
            {
                slot = i;
                break;
            }

            if (_flashes[i].Remaining < lowest)
            {
                lowest = _flashes[i].Remaining;
                slot = i;
            }
        }

        _flashes[slot] = new TargetFlash { NetworkId = networkId, Remaining = seconds };
    }

    private struct PendingImpact
    {
        public bool Active;
        public float Delay;
        public StrikeImpactEvent Hit;
        public bool IsMonster;
        public ImpactMaterial Material;
    }

    private struct TargetFlash
    {
        public ulong NetworkId;
        public float Remaining;
    }
}

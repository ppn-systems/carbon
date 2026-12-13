// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Simulation.ECS.Systems;
using Carbon.Desktop.VectorArt.Animation.Poses;

namespace Carbon.Desktop.Rendering.Effects;

/// <summary>
/// Tracks per-entity jump height deltas across frames to derive smooth vertical velocity,
/// damped landing squash cushions, and takeoff/touchdown dust bursts without altering protocol layout.
/// </summary>
internal sealed class JumpMotionTracker
{
    private const float ReferenceVerticalDenominator = JumpSystem.DefaultPeakHeight / JumpSystem.DefaultDurationSeconds * 2.2f;
    private const float LandingSquashDurationSeconds = 0.18f;
    private const float AirborneThreshold = 0.6f;
    private const float LandingTriggerHeight = 1.5f;
    private const float StaleTimeoutSeconds = 4f;

    private struct ActorJumpTrack
    {
        public float PreviousHeight;
        public float PeakHeightSeen;
        public float SmoothedVelocity;
        public float LandingSquashTimer;
        public float LastSampleTime;
    }

    private readonly Dictionary<ulong, ActorJumpTrack> _tracks = new(64);
    private readonly List<ulong> _pruneScratch = new(16);
    private float _nextPruneTime;

    /// <summary>
    /// Samples the actor's current <paramref name="jumpHeight"/>, advances landing squash,
    /// triggers takeoff/landing dust on <paramref name="dust"/>, and returns the composed <see cref="JumpVisualState"/>.
    /// </summary>
    public JumpVisualState Sample(
        ulong actorKey,
        float jumpHeight,
        float animTime,
        Vector2 footPos,
        float actorRadius,
        bool isWater,
        bool suppressArmPose,
        JumpDustVfx dust)
    {
        ArgumentNullException.ThrowIfNull(dust);

        float clampedHeight = MathF.Max(0f, jumpHeight);
        if (!_tracks.TryGetValue(actorKey, out ActorJumpTrack track))
        {
            track = new ActorJumpTrack
            {
                PreviousHeight = clampedHeight,
                PeakHeightSeen = clampedHeight,
                SmoothedVelocity = 0f,
                LandingSquashTimer = 0f,
                LastSampleTime = animTime,
            };
        }
        else
        {
            float dt = Math.Clamp(animTime - track.LastSampleTime, 0f, 0.1f);
            track.LastSampleTime = animTime;

            if (track.LandingSquashTimer > 0f && dt > 0f)
            {
                track.LandingSquashTimer = MathF.Max(0f, track.LandingSquashTimer - dt);
            }

            if (dt > 1e-4f)
            {
                float instantVel = (clampedHeight - track.PreviousHeight) / dt;
                float blend = Math.Clamp(dt * 18f, 0.2f, 1f);
                track.SmoothedVelocity += (instantVel - track.SmoothedVelocity) * blend;
            }

            bool wasGrounded = track.PreviousHeight <= AirborneThreshold;
            bool isNowAirborne = clampedHeight > AirborneThreshold;
            if (wasGrounded && isNowAirborne)
            {
                track.PeakHeightSeen = clampedHeight;
                track.LandingSquashTimer = 0f;
                dust.SpawnTakeoff(footPos, actorRadius, isWater);
            }
            else if (isNowAirborne)
            {
                track.PeakHeightSeen = MathF.Max(track.PeakHeightSeen, clampedHeight);
            }
            else if (track.PreviousHeight >= LandingTriggerHeight && clampedHeight <= AirborneThreshold)
            {
                float impactStrength = track.PeakHeightSeen / JumpSystem.DefaultPeakHeight;
                track.LandingSquashTimer = LandingSquashDurationSeconds;
                track.PeakHeightSeen = 0f;
                track.SmoothedVelocity = 0f;
                dust.SpawnLanding(footPos, actorRadius, impactStrength, isWater);
            }

            track.PreviousHeight = clampedHeight;
        }

        _tracks[actorKey] = track;
        this.PruneIfDue(animTime);

        float heightRatio = clampedHeight / JumpSystem.DefaultPeakHeight;
        float velocityNorm = Math.Clamp(track.SmoothedVelocity / ReferenceVerticalDenominator, -1f, 1f);
        float landingSquash = 0f;
        if (track.LandingSquashTimer > 0f)
        {
            float elapsedFrac = 1f - Math.Clamp(track.LandingSquashTimer / LandingSquashDurationSeconds, 0f, 1f);
            // Rapid impact compression peaking around t=0.28 and cushioning cleanly back to 0.
            landingSquash = MathF.Sin(MathF.Pow(elapsedFrac, 0.55f) * MathF.PI) * (1f - (0.35f * elapsedFrac));
        }

        return new JumpVisualState(heightRatio, velocityNorm, landingSquash, suppressArmPose);
    }

    /// <summary>Clears cached jump velocity and landing squash tracking for <paramref name="actorKey"/>.</summary>
    public void ClearTrack(ulong actorKey) => _ = _tracks.Remove(actorKey);

    private void PruneIfDue(float animTime)
    {
        if (animTime < _nextPruneTime || _tracks.Count == 0)
        {
            return;
        }

        _nextPruneTime = animTime + 2f;
        _pruneScratch.Clear();
        foreach (KeyValuePair<ulong, ActorJumpTrack> kvp in _tracks)
        {
            if ((animTime - kvp.Value.LastSampleTime) > StaleTimeoutSeconds)
            {
                _pruneScratch.Add(kvp.Key);
            }
        }

        for (int i = 0; i < _pruneScratch.Count; i++)
        {
            _ = _tracks.Remove(_pruneScratch[i]);
        }
    }
}

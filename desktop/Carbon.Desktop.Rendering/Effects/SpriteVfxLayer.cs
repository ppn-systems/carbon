// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Contracts.Entities;
using Carbon.Desktop.Abstractions.Events;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Rendering.Atmospherics;
using Carbon.Desktop.Rendering.Feedback;
using Carbon.Graphics.Batching;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.OpenGL.States;

namespace Carbon.Desktop.Rendering.Effects;

/// <summary>
/// Pre-allocated fixed-capacity world-space runtime player for <see cref="SpriteVfxLibrary"/> animations (ADR-048).
/// Supports delayed bursts, entity-following auras, dynamic point lights, and split NonPremultiplied/Additive batching.
/// </summary>
internal sealed class SpriteVfxLayer
{
    private const int Capacity = 256;

    private readonly ActiveInstance[] _instances = new ActiveInstance[Capacity];
    private readonly List<WorldVfxEvent> _drainScratch = new(32);
    private int _count;
    private ulong _nextSequence;

    /// <summary>Gets or sets the audio sink told about every VFX request (ADR-057), or <see langword="null"/>.</summary>
    public IWorldSoundSink? SoundSink { get; set; }

    public void Update(IWorldReadModel world, SpriteVfxLibrary library, float frameDt)
    {
        _drainScratch.Clear();
        world.DrainVfxEvents(_drainScratch);

        for (int i = 0; i < _drainScratch.Count; i++)
        {
            WorldVfxEvent ev = _drainScratch[i];
            this.SoundSink?.OnWorldVfx(in ev);
            if (!library.TryGet(ev.ClipId, out SpriteVfxLibrary.LoadedClip clip))
            {
                continue;
            }

            float duration = ev.DurationOverrideSeconds > 0f ? ev.DurationOverrideSeconds : clip.NaturalDuration;
            if (_count >= Capacity)
            {
                // Evict the earliest-spawned active instance cleanly without allocating.
                int oldestIdx = 0;
                ulong oldestSeq = _instances[0].Sequence;
                for (int k = 1; k < _count; k++)
                {
                    if (_instances[k].Sequence < oldestSeq)
                    {
                        oldestSeq = _instances[k].Sequence;
                        oldestIdx = k;
                    }
                }

                _instances[oldestIdx] = _instances[--_count];
            }

            bool additive = ev.Additive ?? clip.DefaultAdditive;
            uint tint = ev.TintRgba;
            ColorRgba color = new((byte)(tint & 0xFF), (byte)((tint >> 8) & 0xFF), (byte)((tint >> 16) & 0xFF), (byte)((tint >> 24) & 0xFF));

            _instances[_count++] = new ActiveInstance
            {
                Sequence = ++_nextSequence,
                ClipId = ev.ClipId,
                Position = ev.Position,
                Rotation = clip.Upright ? 0f : ev.Rotation,
                Scale = MathF.Max(0.15f, ev.Scale) * clip.DefaultScale,
                Color = color,
                Additive = additive,
                DelayRemaining = MathF.Max(0f, ev.DelaySeconds),
                Elapsed = 0f,
                Duration = MathF.Max(0.05f, duration),
                FollowEntityId = ev.FollowEntityId,
                FollowLocalPlayer = ev.FollowLocalPlayer,
            };
        }

        IReadOnlyList<RemoteEntityView> remotes = world.RemoteEntities;
        Vector2 localPos = world.LocalPlayerInterpolatedPosition;

        for (int i = _count - 1; i >= 0; i--)
        {
            ref ActiveInstance inst = ref _instances[i];
            if (inst.DelayRemaining > 0f)
            {
                inst.DelayRemaining -= frameDt;
                if (inst.DelayRemaining > 0f)
                {
                    continue;
                }

                inst.Elapsed = -inst.DelayRemaining;
                inst.DelayRemaining = 0f;
            }
            else
            {
                inst.Elapsed += frameDt;
            }

            if (inst.FollowLocalPlayer)
            {
                inst.Position = localPos;
            }
            else if (inst.FollowEntityId != 0UL)
            {
                for (int r = 0; r < remotes.Count; r++)
                {
                    if (remotes[r].NetworkId == inst.FollowEntityId)
                    {
                        inst.Position = remotes[r].Position;
                        break;
                    }
                }
            }

            if (inst.Elapsed >= inst.Duration)
            {
                _instances[i] = _instances[--_count];
            }
        }
    }

    public void AppendLights(List<PointLight> lights, SpriteVfxLibrary library)
    {
        for (int i = 0; i < _count; i++)
        {
            ref readonly ActiveInstance inst = ref _instances[i];
            if (inst.DelayRemaining > 0f || !inst.Additive || !library.TryGet(inst.ClipId, out _))
            {
                continue;
            }

            float fade = 1f - Math.Clamp(inst.Elapsed / inst.Duration, 0f, 1f);
            float radius = 78f * inst.Scale * (0.65f + (0.35f * fade));
            lights.Add(new PointLight(inst.Position, radius, inst.Color, 0.75f * fade));
        }
    }

    public void Draw(SpriteBatch spriteBatch, SpriteVfxLibrary library, in Matrix4x4 viewProj, bool additivePass)
    {
        if (_count == 0 || !library.HasAny)
        {
            return;
        }

        this.DrawPass(spriteBatch, library, in viewProj, additivePass);
    }

    private void DrawPass(SpriteBatch spriteBatch, SpriteVfxLibrary library, in Matrix4x4 viewProj, bool additivePass)
    {
        bool begun = false;
        for (int i = 0; i < _count; i++)
        {
            ref readonly ActiveInstance inst = ref _instances[i];
            if (inst.DelayRemaining > 0f || inst.Additive != additivePass || !library.TryGet(inst.ClipId, out SpriteVfxLibrary.LoadedClip clip))
            {
                continue;
            }

            if (!begun)
            {
                spriteBatch.Begin(
                    DepthSortMode.YSorted,
                    additivePass ? BlendState.Additive : BlendState.NonPremultiplied,
                    transformMatrix: viewProj);
                begun = true;
            }

            int frameIdx = Math.Clamp((int)(inst.Elapsed * clip.Fps) % clip.Frames.Length, 0, clip.Frames.Length - 1);
            RectangleF src = clip.Frames[frameIdx];
            float progress = Math.Clamp(inst.Elapsed / inst.Duration, 0f, 1f);
            byte alpha = progress > 0.8f
                ? (byte)(inst.Color.A * (1f - ((progress - 0.8f) / 0.2f)))
                : inst.Color.A;

            ColorRgba drawColor = new(inst.Color.R, inst.Color.G, inst.Color.B, alpha);
            spriteBatch.Draw(
                clip.Texture,
                inst.Position,
                src,
                drawColor,
                inst.Rotation,
                clip.Origin,
                new Vector2(inst.Scale, inst.Scale),
                SpriteEffects.None,
                0f,
                inst.Position.Y,
                0);
        }

        if (begun)
        {
            spriteBatch.End();
        }
    }

    private struct ActiveInstance
    {
        public ulong Sequence;
        public VfxClipId ClipId;
        public Vector2 Position;
        public float Rotation;
        public float Scale;
        public ColorRgba Color;
        public bool Additive;
        public float DelayRemaining;
        public float Elapsed;
        public float Duration;
        public ulong FollowEntityId;
        public bool FollowLocalPlayer;
    }
}

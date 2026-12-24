// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Contracts.Entities;
using Carbon.Desktop.Abstractions.Events;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Rendering.Atmospherics;
using Carbon.Graphics.Batching;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.OpenGL.States;
using Carbon.Desktop.Abstractions.Audio;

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

    /// <summary>How long a badge stays before it starts to fade.</summary>
    private const float BadgeHoldSeconds = 0.45f;

    private const float BadgeFadeSeconds = 0.2f;
    private const float BadgeStaggerSeconds = 0.15f;

    /// <summary>The frame a badge stops on: the last before its sheet turns into a white outline.</summary>
    private const int BadgeHeldFrame = 6;

    private const float BadgeRise = 56f;
    private const float BadgeSpacing = 30f;

    /// <summary>World units per sheet pixel of a badge drawn without pixel art, 48 units for its 128-pixel frame.</summary>
    private const float SmoothBadgeScale = 0.375f;

    /// <summary>Gets or sets what the settings and the frame ask of the sheets.</summary>
    public VfxPresentation Presentation { get; set; }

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
            if (!library.TryGet(ev.ClipId, this.Presentation.ArtPixel > 0f, out SpriteVfxLibrary.LoadedClip clip))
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

            // A badge is a sign to read: added light would wash it to a white blot on bright ground.
            bool additive = !VfxPixelSnap.IsBadge(ev.ClipId) && (ev.Additive ?? clip.DefaultAdditive);
            uint tint = ev.TintRgba;
            ColorRgba color = new((byte)(tint & 0xFF), (byte)((tint >> 8) & 0xFF), (byte)((tint >> 16) & 0xFF), (byte)((tint >> 24) & 0xFF));

            ActiveInstance added = new()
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
            if (VfxPixelSnap.IsBadge(ev.ClipId))
            {
                this.Queue(ref added);
            }

            _instances[_count++] = added;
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
            if (inst.DelayRemaining > 0f || !inst.Additive || !library.TryGet(inst.ClipId, this.Presentation.ArtPixel > 0f, out _))
            {
                continue;
            }

            float fade = 1f - Math.Clamp(inst.Elapsed / inst.Duration, 0f, 1f);
            float radius = 78f * inst.Scale * (0.65f + (0.35f * fade));
            lights.Add(new PointLight(inst.Position, radius, inst.Color, 0.75f * fade));
        }
    }

    /// <summary>Puts a badge behind the ones already on the same figure: 150 ms after the last and one place along.</summary>
    private void Queue(ref ActiveInstance badge)
    {
        int ahead = 0;
        for (int i = 0; i < _count; i++)
        {
            ref readonly ActiveInstance other = ref _instances[i];
            bool sameFigure = VfxPixelSnap.IsBadge(other.ClipId) &&
                other.FollowEntityId == badge.FollowEntityId &&
                other.FollowLocalPlayer == badge.FollowLocalPlayer &&
                (other.FollowLocalPlayer || other.FollowEntityId != 0UL || other.Position == badge.Position);
            if (!sameFigure)
            {
                continue;
            }

            ahead++;
            float otherStartsIn = other.DelayRemaining > 0f ? other.DelayRemaining : -other.Elapsed;
            badge.DelayRemaining = MathF.Max(badge.DelayRemaining, otherStartsIn + BadgeStaggerSeconds);
        }

        badge.Slot = ahead % 3;
        badge.Rotation = 0f;
        badge.Duration = BadgeHoldSeconds + BadgeFadeSeconds;
    }

    /// <summary>Gets the draw scale of a sheet that asks for <paramref name="scale"/> world units per pixel of its file.</summary>
    internal static float DrawScale(float scale, float shrink, float artPixel) =>
        artPixel > 0f ? VfxPixelSnap.SheetScale(scale * shrink, artPixel) : scale;

    /// <summary>Gets the sheet effects in play, those still waiting to start included.</summary>
    internal int ActiveCount => _count;

    /// <summary>Gets how the effect at <paramref name="index"/> would be drawn now; <see langword="false"/> while it waits.</summary>
    internal bool TryDescribe(int index, SpriteVfxLibrary library, out SheetDraw draw)
    {
        draw = default;
        ref readonly ActiveInstance inst = ref _instances[index];
        if (inst.DelayRemaining > 0f || !library.TryGet(inst.ClipId, this.Presentation.ArtPixel > 0f, out SpriteVfxLibrary.LoadedClip clip))
        {
            return false;
        }

        draw = this.Place(in inst, clip);
        return true;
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
            float art = this.Presentation.ArtPixel;
            if (inst.DelayRemaining > 0f || inst.Additive != additivePass ||
                !library.TryGet(inst.ClipId, art > 0f, out SpriteVfxLibrary.LoadedClip clip))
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

            SheetDraw draw = this.Place(in inst, clip);
            spriteBatch.Draw(
                clip.Texture,
                draw.Position,
                clip.Frames[draw.Frame],
                new ColorRgba(inst.Color.R, inst.Color.G, inst.Color.B, draw.Alpha),
                draw.Rotation,
                art > 0f ? new Vector2(MathF.Round(clip.Origin.X), MathF.Round(clip.Origin.Y)) : clip.Origin,
                new Vector2(draw.Scale, draw.Scale),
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

    /// <summary>Where, how large and how opaque one sheet frame is drawn.</summary>
    private SheetDraw Place(in ActiveInstance inst, SpriteVfxLibrary.LoadedClip clip)
    {
        float art = this.Presentation.ArtPixel;
        bool badge = VfxPixelSnap.IsBadge(inst.ClipId);
        Vector2 position = inst.Position;
        float scale = inst.Scale;
        float fadeFrom = inst.Duration * 0.8f;
        int frame = (int)(inst.Elapsed * clip.Fps) % clip.Frames.Length;

        if (badge)
        {
            // Slots run centre, right, left, so no two badges of one figure overlap.
            float along = inst.Slot == 0 ? 0f : inst.Slot == 1 ? BadgeSpacing : -BadgeSpacing;
            position += new Vector2(along, -BadgeRise);
            scale = art > 0f ? art / clip.Shrink : SmoothBadgeScale;
            fadeFrom = BadgeHoldSeconds;
            frame = Math.Min((int)(inst.Elapsed * clip.Fps), Math.Min(BadgeHeldFrame, clip.Frames.Length - 1));
        }

        float fade = inst.Elapsed > fadeFrom ? Math.Clamp(1f - ((inst.Elapsed - fadeFrom) / (inst.Duration - fadeFrom)), 0f, 1f) : 1f;
        byte alpha = (byte)(inst.Color.A * fade * this.Presentation.Opacity(inst.Additive));

        return new SheetDraw(
            art > 0f ? VfxPixelSnap.Position(position, art) : position,
            art > 0f ? VfxPixelSnap.Rotation(inst.Rotation) : inst.Rotation,
            DrawScale(scale, clip.Shrink, art),
            Math.Clamp(frame, 0, clip.Frames.Length - 1),
            alpha);
    }

    /// <summary>One sheet frame as drawn.</summary>
    internal readonly record struct SheetDraw(Vector2 Position, float Rotation, float Scale, int Frame, byte Alpha);

    private struct ActiveInstance
    {
        public int Slot;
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

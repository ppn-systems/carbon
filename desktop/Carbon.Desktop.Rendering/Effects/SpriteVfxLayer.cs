// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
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

    private readonly SheetInstance[] _instances = new SheetInstance[Capacity];
    private readonly List<WorldVfxEvent> _drainScratch = new(32);
    private int _count;
    private ulong _nextSequence;

    /// <summary>Gets or sets what the settings and the frame ask of the sheets.</summary>
    public VfxPresentation Presentation { get; set; }

    /// <summary>Drops every sheet playing.</summary>
    public void Forget() => _count = 0;

    /// <summary>Gets or sets the audio sink told about every VFX request (ADR-057), or <see langword="null"/>.</summary>
    public IWorldSoundSink? SoundSink { get; set; }

    public void Update(IWorldReadModel world, SpriteVfxLibrary library, float frameDt)
    {
        _drainScratch.Clear();
        world.Events.DrainVfxEvents(_drainScratch);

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
            bool additive = !VfxBadges.IsBadge(ev.ClipId) && (ev.Additive ?? clip.DefaultAdditive);
            uint tint = ev.TintRgba;
            ColorRgba color = new((byte)(tint & 0xFF), (byte)((tint >> 8) & 0xFF), (byte)((tint >> 16) & 0xFF), (byte)((tint >> 24) & 0xFF));

            SheetInstance added = new()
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
                CasterEntityId = ev.CasterEntityId,
            };
            if (VfxBadges.IsBadge(ev.ClipId))
            {
                VfxBadges.Queue(ref added, _instances.AsSpan(0, _count));
            }

            _instances[_count++] = added;
        }

        IReadOnlyList<RemoteEntityView> remotes = world.RemoteEntities;
        Vector2 localPos = world.LocalPlayerInterpolatedPosition;

        for (int i = _count - 1; i >= 0; i--)
        {
            ref SheetInstance inst = ref _instances[i];
            if (inst.CasterEntityId != 0UL && !IsAlive(remotes, inst.CasterEntityId))
            {
                _instances[i] = _instances[--_count];
                continue;
            }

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

    private static bool IsAlive(IReadOnlyList<RemoteEntityView> remotes, ulong networkId)
    {
        for (int i = 0; i < remotes.Count; i++)
        {
            if (remotes[i].NetworkId == networkId)
            {
                return remotes[i].CurrentHealth > 0f;
            }
        }

        return false;
    }

    public void AppendLights(List<PointLight> lights, SpriteVfxLibrary library)
    {
        for (int i = 0; i < _count; i++)
        {
            ref readonly SheetInstance inst = ref _instances[i];
            if (inst.DelayRemaining > 0f || !inst.Additive || !library.TryGet(inst.ClipId, this.Presentation.ArtPixel > 0f, out _))
            {
                continue;
            }

            float fade = 1f - Math.Clamp(inst.Elapsed / inst.Duration, 0f, 1f);
            float radius = 78f * inst.Scale * (0.65f + (0.35f * fade));
            lights.Add(new PointLight(inst.Position, radius, inst.Color, 0.75f * fade));
        }
    }

    /// <summary>Gets the draw scale of a sheet that asks for <paramref name="scale"/> world units per pixel of its file.</summary>
    internal static float DrawScale(float scale, float shrink, float artPixel) =>
        artPixel > 0f ? VfxPixelSnap.SheetScale(scale * shrink, artPixel) : scale;

    /// <summary>Gets the box in world units of the badges over the own character (<see cref="VfxBadges.HeroBox"/>).</summary>
    internal RectangleF HeroBadgeBox => VfxBadges.HeroBox(_instances.AsSpan(0, _count));

    /// <summary>Gets the sheet effects in play, those still waiting to start included.</summary>
    internal int ActiveCount => _count;

    /// <summary>Gets how the effect at <paramref name="index"/> would be drawn now; <see langword="false"/> while it waits.</summary>
    internal bool TryDescribe(int index, SpriteVfxLibrary library, out SheetDraw draw)
    {
        draw = default;
        ref readonly SheetInstance inst = ref _instances[index];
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
            ref readonly SheetInstance inst = ref _instances[i];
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
                inst.Position.Y);
        }

        if (begun)
        {
            spriteBatch.End();
        }
    }

    /// <summary>Where, how large and how opaque one sheet frame is drawn.</summary>
    private SheetDraw Place(in SheetInstance inst, SpriteVfxLibrary.LoadedClip clip)
    {
        float art = this.Presentation.ArtPixel;
        bool badge = VfxBadges.IsBadge(inst.ClipId);
        Vector2 position = inst.Position;
        float scale = inst.Scale;
        float fadeFrom = inst.Duration * 0.8f;
        int frame = (int)(inst.Elapsed * clip.Fps) % clip.Frames.Length;

        if (badge)
        {
            position += VfxBadges.Offset(inst.Slot);
            scale = VfxBadges.Scale(art, clip.Shrink);
            fadeFrom = VfxBadges.HoldSeconds;
            frame = VfxBadges.Frame(inst.Elapsed, clip.Fps, clip.Frames.Length);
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
}

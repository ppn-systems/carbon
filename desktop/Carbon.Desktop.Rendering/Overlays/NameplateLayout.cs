// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Contracts.Entities;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Rendering.Feedback;
using Carbon.Desktop.Rendering.World.Actors;
using Carbon.Desktop.Rendering.World.Boats;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.Overlays;

/// <summary>
/// The frame of the plates over monsters, villagers, players, pets and the own character: who has one, and where each goes
/// so that none overlap. <see cref="NameplateRenderer"/> paints the result.
/// </summary>
internal sealed class NameplateLayout
{
    private const float NameplateRadiusSq = 380f * 380f;
    private const float VillagerRadiusSq = 160f * 160f;
    private const ulong LocalPlateId = ulong.MaxValue;

    // Screen pixels a plate keeps from the sail beside its owner.
    private const float SailGap = 6f;

    private readonly NameplatePlacement _placement = new();
    private readonly NameplateMemories _memories = new();
    private readonly PlateWriter _writer = new();
    private readonly NameplatePlate[] _plates = new NameplatePlate[NameplatePlacement.Capacity];
    private RectangleF _targetHead;
    private float _lastTime;

    /// <summary>Gets the plates of the last <see cref="Layout"/>; one with no alpha is not drawn.</summary>
    public ReadOnlySpan<NameplatePlate> Plates => _plates.AsSpan(0, _placement.Count);

    /// <summary>
    /// Gets the screen y of the top of the plate of <paramref name="id"/>, as last placed; positive infinity when it has
    /// none on screen.
    /// </summary>
    public float TextTopOf(ulong id)
    {
        RectangleF box = this.BoxOf(id);
        return box.Width > 0f ? box.Y : float.PositiveInfinity;
    }

    /// <summary>Gets the box of the hero's own plate on screen, as last placed; empty when it has none.</summary>
    public RectangleF HeroPlateBox => this.BoxOf(LocalPlateId);

    /// <summary>Chooses, sizes and places every plate of this frame.</summary>
    public void Layout(in OverlayFrame frame)
    {
        float dt = Math.Clamp(frame.Time - _lastTime, 0f, 0.1f);
        _lastTime = frame.Time;
        _placement.Clear(frame.Scale);
        _memories.BeginFrame();
        _targetHead = default;

        IWorldReadModel world = frame.World;
        ulong target = frame.Feedback.TryResolveTargetEntity(world, world, frame.Feedback.AimedWorldPosition, out RemoteEntityView current, out _)
            ? current.NetworkId
            : 0UL;
        ulong hovered = CombatFeedbackTracker.TryResolveHovered(world, frame.Feedback.AimedWorldPosition, out RemoteEntityView aimed)
            ? aimed.NetworkId
            : 0UL;

        IReadOnlyList<RemoteEntityView> remotes = world.RemoteEntities;
        for (int i = 0; i < remotes.Count; i++)
        {
            RemoteEntityView r = remotes[i];
            if (r.Kind is EntityKind.Projectile or EntityKind.LootDrop || string.IsNullOrEmpty(r.Name) || frame.IsMaskedOut(r.Position))
            {
                continue;
            }

            this.Consider(in r, in frame, target, hovered, dt);
        }

        if (frame.RealmTitles && world.LocalPlayerHealth > 0f && !string.IsNullOrWhiteSpace(world.ActiveCharacterName))
        {
            this.LayoutHero(in frame);
        }

        OverlayReserve reserve = PlateClearance.Of(in frame, in _targetHead);
        _placement.Solve(in reserve, dt);
        this.Settle(dt, frame.Feel.ReduceMotion);
    }

    private RectangleF BoxOf(ulong id)
    {
        for (int i = 0; i < _placement.Count; i++)
        {
            if (_plates[i].Id == id && _placement.IsShown(i))
            {
                return _placement.RectOf(i);
            }
        }

        return default;
    }

    // Asks for a place for one actor, if it has a plate at all.
    private void Consider(in RemoteEntityView r, in OverlayFrame frame, ulong target, ulong hovered, float dt)
    {
        IWorldReadModel world = frame.World;
        float distSq = Vector2.DistanceSquared(world.LocalPlayerInterpolatedPosition, r.Position);
        bool isTarget = r.NetworkId == target || r.NetworkId == hovered;
        float radiusSq = r.Kind == EntityKind.Npc ? VillagerRadiusSq : NameplateRadiusSq;
        // A newcomer gets its plate once it is there (ADR-134).
        bool wanted = (distSq <= radiusSq || isTarget) && PlateNight.Shows(in r, distSq, frame.Darkness, frame.LightSpan) &&
            !(r.Kind == EntityKind.Monster && ArrivalBeats.IsArriving(r.Rank, r.ArrivalSeconds));
        if (!wanted && _memories.AlphaOf(r.NetworkId) <= 0f)
        {
            return;
        }

        Vector2 crownWorld = FigureCrown.Over(in r, frame.Art, world);
        crownWorld.Y = MathF.Min(crownWorld.Y, FigureCrown.AboveCatch(world, frame.Art, in r, frame.Feel.ReduceMotion));
        Vector2 head = frame.Camera.Camera.WorldToScreen(in crownWorld);
        if (head.X < -90f || head.X > frame.Width + 90f || head.Y < -70f || head.Y > frame.Height + 70f)
        {
            return;
        }

        if (isTarget && r.NetworkId == (target != 0UL ? target : hovered))
        {
            _targetHead = PlateClearance.HeadUnder(in frame, crownWorld);
        }

        bool attacking = r.Kind == EntityKind.Monster && _memories.Attacking(r.NetworkId, r.AttackAnimRemaining > 0f, dt);
        NameplatePlate plate = new()
        {
            Id = r.NetworkId,
            Tier = NameplateTiers.Of(in r, isTarget, attacking),
            Wanted = wanted,
            Scale = frame.Scale,
            CentreX = MathF.Floor(head.X),
            Bottom = MathF.Floor(head.Y),
            Attacking = r.AttackAnimRemaining > 0f,
        };
        _writer.Write(ref plate, in r, in frame, distSq);
        if (BoatAboard.Is(world, in r))
        {
            plate.Sail = PlateClearance.Sail(in frame, r.EquippedWeaponId, ActorClipResolver.Facing(in r), r.Position);
        }

        if (plate.BarWidth > 0f)
        {
            plate.Health = Math.Clamp(r.CurrentHealth / r.MaxHealth, 0f, 1f);
            plate.Ghost = frame.Feedback.GetEntityGhostRatio(r.NetworkId, r.CurrentHealth, r.MaxHealth);
        }

        Vector2 feet = new(r.Position.X, r.Position.Y + (r.Radius > 0f ? r.Radius : HeroOutline.FootOffset));
        PlatePriority priority = !wanted ? PlatePriority.Leaving : isTarget ? PlatePriority.Target : PlatePriority.Near;
        this.Place(in plate, frame.Camera.Camera.WorldToScreen(in feet).Y, priority, distSq, mustShow: isTarget);
    }

    private void LayoutHero(in OverlayFrame frame)
    {
        IWorldReadModel world = frame.World;
        Vector2 feet = HeroOutline.LocalFeet(world, frame.Art);
        Vector2 crown = new(feet.X, feet.Y - HeroOutline.LocalHeight(world, frame.Art) - FigureCrown.Clearance);
        Vector2 head = frame.Camera.Camera.WorldToScreen(in crown);
        if (head.X < -90f || head.X > frame.Width + 90f || head.Y < -70f || head.Y > frame.Height + 70f)
        {
            return;
        }

        NameplatePlate plate = new()
        {
            Id = LocalPlateId,
            Tier = NameplateTier.Tag,
            Wanted = true,
            CentreX = MathF.Floor(head.X),
            Bottom = MathF.Floor(head.Y),
        };
        _writer.WriteHero(ref plate, in frame);
        if (BoatAboard.IsLocal(world))
        {
            plate.Sail = PlateClearance.Sail(in frame, HeroOutline.HeldItemId(world), world.LocalFacingDirection, world.LocalPlayerInterpolatedPosition);
        }

        this.Place(in plate, frame.Camera.Camera.WorldToScreen(in feet).Y, PlatePriority.Near, 0f, mustShow: true);
    }

    // Takes each plate to the place it was given and steps its fade.
    private void Settle(float dt, bool reduceMotion)
    {
        for (int i = 0; i < _placement.Count; i++)
        {
            ref NameplatePlate plate = ref _plates[i];
            bool shown = _placement.IsShown(i);
            if (shown)
            {
                RectangleF rect = _placement.RectOf(i);
                Vector2 offset = _memories.Move(plate.Id, _placement.SeatOf(i), new Vector2(rect.X, rect.Y) - plate.Own, dt, reduceMotion);
                plate.CentreX += offset.X;
                plate.Bottom += offset.Y;
            }

            plate.Alpha = _memories.Step(plate.Id, plate.Wanted, shown, dt);
        }
    }

    // The room a plate takes: its rows from the bottom up.
    private void Place(in NameplatePlate plate, float feetY, PlatePriority priority, float distSq, bool mustShow)
    {
        OverlayScale scale = plate.Scale;
        float diamonds = plate.Diamonds * scale.Round(NameplatePlate.DiamondStep) * 2f;
        float width = plate.BarWidth > 0f ? plate.BarWidth + diamonds + scale.Line(3f) : 0f;
        float height = plate.BarWidth > 0f ? plate.BarHeight + scale.Line(2f) : 0f;
        if (plate.Title is not null)
        {
            width = MathF.Max(width, plate.TextWidth + (scale.Round(NameplatePlate.QuadPad) * 2f));
            height += plate.LineHeight + plate.RealmHeight + (plate.BarWidth > 0f ? scale.Round(NameplatePlate.RowGap - 1f) : 0f);
        }

        if (plate.Tier == NameplateTier.Pip)
        {
            width = height = scale.Round(NameplatePlate.PipSize + 4f);
        }

        float centre = plate.CentreX;
        if (plate.Sail.Width > 0f)
        {
            centre = centre < plate.Sail.X + (plate.Sail.Width * 0.5f)
                ? MathF.Floor(MathF.Min(centre, plate.Sail.X - scale.Round(SailGap) - (width * 0.5f)))
                : MathF.Ceiling(MathF.Max(centre, plate.Sail.X + plate.Sail.Width + scale.Round(SailGap) + (width * 0.5f)));
        }

        RectangleF rect = new(MathF.Floor(centre - (width * 0.5f)), plate.Bottom - height, width, height);
        int slot = _placement.Add(in rect, feetY, priority, distSq, _memories.SeatOf(plate.Id), mustShow);
        if (slot >= 0)
        {
            _plates[slot] = plate;
            _plates[slot].CentreX = centre;
            _plates[slot].Own = new Vector2(rect.X, rect.Y);
        }
    }
}

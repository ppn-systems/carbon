// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Contracts.Entities;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Rendering.Atmospherics;
using Carbon.Desktop.Rendering.Camera;
using Carbon.Desktop.Rendering.Feedback;
using Carbon.Desktop.Rendering.World.Actors;
using Carbon.Desktop.Rendering.World.Terrain;
using Carbon.Desktop.Ui.Fonts;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Animation;
using Carbon.Desktop.VectorArt.Characters;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Maps.Building;
using Carbon.Progression.Actors;
using Carbon.Progression.Config;

namespace Carbon.Desktop.Rendering.Overlays;

/// <summary>
/// Plates over monsters, villagers, players, pets and the own character. <see cref="Layout"/> chooses what each one says
/// and where it goes, so that none overlap; the two draw calls then paint the placed plates.
/// </summary>
internal sealed class NameplateRenderer
{
    private const float NameplateRadiusSq = 380f * 380f;
    private const float VillagerRadiusSq = 160f * 160f;
    private const float DarkNameplateMinRadius = 135f;
    private const ulong LocalPlateId = ulong.MaxValue;
    private const float QuadPad = 4f;
    private const float LevelGap = 5f;
    private const float RowGap = 2f;
    private const float DiamondStep = 8f;
    private const float PipSize = 6f;

    private readonly NameplatePlacement _placement = new();
    private readonly NameplateFades _fades = new();
    private readonly NameplateTitleCache _titles = new();
    private readonly Plate[] _plates = new Plate[NameplatePlacement.Capacity];
    private float _lastTime;

    private struct Plate
    {
        public ulong Id;
        public NameplateTier Tier;
        public bool Wanted;
        public float CentreX;
        public float Bottom;
        public NameplateTitle? Title;
        public BitmapFont? NameFont;
        public BitmapFont? RealmFont;
        public float BarWidth;
        public float BarHeight;
        public float Health;
        public float Ghost;
        public bool Attacking;
        public ColorRgba Fill;
        public ColorRgba NameColor;
        public ColorRgba LevelColor;
        public ColorRgba RealmColor;
        public ColorRgba Accent;
        public int Diamonds;
        public float Alpha;
    }

    /// <summary>Chooses, sizes and places every plate of this frame.</summary>
    public void Layout(
        IWorldReadModel world,
        IVectorArtLibrary? art,
        CombatFeedbackTracker feedback,
        CameraRig2D cameraRig,
        BitmapFont font,
        GameFontSet? fontSet,
        int viewportWidth,
        int viewportHeight,
        float animTime,
        float nightDarkness,
        ReadOnlySpan<PointLight> lights,
        bool showRealmTitles,
        BuildingGrid? buildings,
        RoofRenderer? interiorRoofs,
        int activeBuilding)
    {
        float dt = Math.Clamp(animTime - _lastTime, 0f, 0.1f);
        _lastTime = animTime;
        _placement.Clear();
        _fades.BeginFrame();

        Vector2 playerPos = world.LocalPlayerInterpolatedPosition;
        bool filterExterior = activeBuilding >= 0 && interiorRoofs is not null && buildings is not null;
        ulong target = feedback.TryResolveTargetEntity(world, world, feedback.AimedWorldPosition, out RemoteEntityView aimed, out _)
            ? aimed.NetworkId
            : 0UL;
        ProgressionConfig? progression = world.Progression?.Current;
        int heroLevel = progression?.GetEquivalentStage(world.LocalPlayerPower) ?? 1;

        IReadOnlyList<RemoteEntityView> remotes = world.RemoteEntities;
        for (int i = 0; i < remotes.Count; i++)
        {
            RemoteEntityView r = remotes[i];
            if (r.Kind is EntityKind.Projectile or EntityKind.LootDrop || string.IsNullOrEmpty(r.Name) ||
                (filterExterior && !interiorRoofs!.IsWorldPositionInBuilding(buildings!, r.Position, activeBuilding)))
            {
                continue;
            }

            float distSq = Vector2.DistanceSquared(playerPos, r.Position);
            bool isTarget = r.NetworkId == target;
            float radiusSq = r.Kind == EntityKind.Npc ? VillagerRadiusSq : NameplateRadiusSq;
            bool wanted = (distSq <= radiusSq || isTarget) && ShouldShowMonsterOverlay(in r, distSq, nightDarkness, lights);
            if (!wanted && _fades.AlphaOf(r.NetworkId) <= 0f)
            {
                continue;
            }

            Vector2 crownWorld = ResolveHeadCrownWorld(in r, art, world);
            Vector2 head = cameraRig.Camera.WorldToScreen(in crownWorld);
            if (head.X < -90f || head.X > viewportWidth + 90f || head.Y < -70f || head.Y > viewportHeight + 70f)
            {
                continue;
            }

            bool attacking = r.Kind == EntityKind.Monster && _fades.Attacking(r.NetworkId, r.AttackAnimRemaining > 0f, dt);
            Plate plate = new()
            {
                Id = r.NetworkId,
                Tier = NameplateTiers.Of(in r, isTarget, attacking),
                Wanted = wanted,
                CentreX = MathF.Floor(head.X),
                Bottom = MathF.Floor(head.Y),
                Attacking = r.AttackAnimRemaining > 0f,
                Accent = ResolveAccent(in r, art),
            };
            this.Describe(ref plate, in r, world, progression, font, fontSet, distSq, heroLevel, showRealmTitles);
            if (plate.BarWidth > 0f)
            {
                plate.Health = Math.Clamp(r.CurrentHealth / r.MaxHealth, 0f, 1f);
                plate.Ghost = feedback.GetEntityGhostRatio(r.NetworkId, r.CurrentHealth, r.MaxHealth);
            }

            PlatePriority priority = !wanted ? PlatePriority.Leaving
                : isTarget ? PlatePriority.Target
                : r.Kind == EntityKind.Player ? PlatePriority.Player
                : PlatePriority.Other;
            this.Place(in plate, priority, distSq);
        }

        if (showRealmTitles && world.LocalPlayerHealth > 0f && !string.IsNullOrWhiteSpace(world.ActiveCharacterName))
        {
            this.LayoutLocal(world, art, cameraRig, font, fontSet, progression, viewportWidth, viewportHeight);
        }

        _placement.Solve();
        for (int i = 0; i < _placement.Count; i++)
        {
            ref Plate plate = ref _plates[i];
            plate.Alpha = _fades.Step(plate.Id, plate.Wanted, _placement.IsShown(i), dt);
            plate.Bottom -= _placement.LiftOf(i);
        }
    }

    public void DrawGeometry(GeometryBatch batch, float animTime, bool reduceFlashes)
    {
        for (int i = 0; i < _placement.Count; i++)
        {
            ref readonly Plate plate = ref _plates[i];
            if (plate.Alpha <= 0f)
            {
                continue;
            }

            if (plate.Tier == NameplateTier.Pip)
            {
                NameplateStyle.DrawDiamond(batch, new Vector2(plate.CentreX, plate.Bottom - 4f), PipSize, plate.Accent, plate.Alpha);
                continue;
            }

            float barTop = plate.Bottom - 1f - plate.BarHeight;
            if (plate.BarWidth > 0f)
            {
                DrawBar(batch, in plate, barTop, animTime, reduceFlashes);
            }

            if (plate.Title is { } title && plate.NameFont is not null)
            {
                float textBottom = plate.BarWidth > 0f ? barTop - RowGap : plate.Bottom;
                float width = NameRowWidth(title);
                float height = title.LineHeight;
                if (title.Realm.Length > 0)
                {
                    width = MathF.Max(width, title.RealmWidth);
                    height += title.RealmHeight;
                }

                RectangleF quad = new(MathF.Floor(plate.CentreX - (width * 0.5f) - QuadPad), textBottom - height, width + (QuadPad * 2f), height);
                NameplateStyle.DrawSoftQuad(batch, in quad, plate.Alpha);
            }
        }
    }

    public void DrawText(SpriteBatch spriteBatch)
    {
        for (int i = 0; i < _placement.Count; i++)
        {
            ref readonly Plate plate = ref _plates[i];
            if (plate.Alpha <= 0f || plate.Title is not { } title || plate.NameFont is not { } nameFont)
            {
                continue;
            }

            float textBottom = plate.BarWidth > 0f ? plate.Bottom - 1f - plate.BarHeight - RowGap : plate.Bottom;
            float nameY = textBottom - title.LineHeight;
            float x = MathF.Floor(plate.CentreX - (NameRowWidth(title) * 0.5f));
            ColorRgba outline = NameplateStyle.Outline(plate.Alpha);
            if (title.Level.Length > 0 && plate.Tier == NameplateTier.Full)
            {
                spriteBatch.DrawOutlinedString(nameFont, title.Level, new Vector2(x, nameY), NameplateStyle.Fade(plate.LevelColor, plate.Alpha), outline, 1, 1f);
                x += MathF.Floor(title.LevelWidth + LevelGap);
            }
            else
            {
                x = MathF.Floor(plate.CentreX - (title.NameWidth * 0.5f));
            }

            spriteBatch.DrawOutlinedString(nameFont, title.Name, new Vector2(x, nameY), NameplateStyle.Fade(plate.NameColor, plate.Alpha), outline, 1, 1f);
            if (title.Realm.Length > 0 && plate.RealmFont is { } realmFont)
            {
                Vector2 realmPos = new(MathF.Floor(plate.CentreX - (title.RealmWidth * 0.5f)), nameY - title.RealmHeight);
                spriteBatch.DrawOutlinedString(realmFont, title.Realm, realmPos, NameplateStyle.Fade(plate.RealmColor, plate.Alpha), outline, 1, 1f);
            }
        }
    }

    /// <summary>
    /// The point above a remote actor's head that its health bar, name and title hang from: the drawn height of its rig
    /// (rank and pet scale), raised by the saddle when it rides.
    /// </summary>
    internal static Vector2 ResolveHeadCrownWorld(in RemoteEntityView remote, IVectorArtLibrary? art, IWorldReadModel world)
    {
        float radius = remote.Radius > 0f ? remote.Radius : 7f;
        float footY = remote.Position.Y + radius;
        float worldHeight = MathF.Max(28f, radius * 3.8f);

        if (art is not null)
        {
            if (remote.Kind is EntityKind.Monster or EntityKind.Pet && art.TryGetMonster(remote.ArchetypeId, out CompiledVectorRig? mr))
            {
                worldHeight = ActorClipResolver.DrawnHeight(mr, in remote);
            }
            else if (remote.Kind == EntityKind.Npc && art.TryGetNpc(remote.ArchetypeId, out CompiledVectorRig? nr))
            {
                worldHeight = nr.WorldHeight;
            }
            else if (remote.Kind == EntityKind.Player && CharacterLookResolver.TryResolve(art, world.Races.Current, remote.Look, out CompiledVectorRig? cr, out _) && cr is not null)
            {
                worldHeight = cr.WorldHeight;
            }
        }

        // A dead player lies on the ground, not in the saddle.
        float lift = remote.Kind == EntityKind.Player && (remote.MaxHealth <= 0f || remote.CurrentHealth > 0f)
            ? MountRenderer.LiftOf(world, remote.EquippedWeaponId, remote.VisualEffects, remote.Position)
            : 0f;
        return new Vector2(remote.Position.X, footY - worldHeight - lift - 4f);
    }

    /// <summary>
    /// Hides passive monster HP bars and nameplates outside a tightened nocturnal radius unless lit by fire/magic or already engaged (ADR-068).
    /// </summary>
    internal static bool ShouldShowMonsterOverlay(in RemoteEntityView r, float distSq, float nightDarkness, ReadOnlySpan<PointLight> lights)
    {
        if (r.Kind != EntityKind.Monster || nightDarkness <= 0.05f ||
            r.CurrentHealth < r.MaxHealth - 0.5f || r.AttackAnimRemaining > 0f)
        {
            return true;
        }

        float darkness = Math.Clamp(nightDarkness, 0f, 1f);
        float visibleRadius = 380f + ((DarkNameplateMinRadius - 380f) * darkness);
        if (distSq <= visibleRadius * visibleRadius)
        {
            return true;
        }

        for (int i = 0; i < lights.Length; i++)
        {
            ref readonly PointLight light = ref lights[i];
            if (light.Intensity <= 0.05f || light.Radius <= 1f)
            {
                continue;
            }

            float litRadius = light.Radius * 0.9f;
            if (Vector2.DistanceSquared(r.Position, light.Position) <= litRadius * litRadius)
            {
                return true;
            }
        }

        return false;
    }

    private static float NameRowWidth(NameplateTitle title) =>
        title.Level.Length > 0 ? title.LevelWidth + LevelGap + title.NameWidth : title.NameWidth;

    // Fills in what the plate shows for its tier: fonts, strings, colours and the size of its bar.
    private void Describe(
        ref Plate plate,
        in RemoteEntityView r,
        IWorldReadModel world,
        ProgressionConfig? progression,
        BitmapFont font,
        GameFontSet? fontSet,
        float distSq,
        int heroLevel,
        bool showRealmTitles)
    {
        bool boss = r.Rank == MonsterRank.Boss;
        bool hurt = NameplateTiers.IsHurt(in r);
        (plate.BarWidth, plate.BarHeight) = r.MaxHealth <= 0f ? (0f, 0f) : plate.Tier switch
        {
            NameplateTier.Full => (r.MaxHealth >= 120f ? 76f : 68f, 9f),
            NameplateTier.Named => (boss ? 72f : 52f, 6f),
            NameplateTier.SmallBar => (36f, 5f),
            NameplateTier.Tag => hurt ? (52f, 6f) : (0f, 0f),
            NameplateTier.Pip or _ => (0f, 0f),
        };
        plate.Fill = r.Kind switch
        {
            EntityKind.Player or EntityKind.Pet => new ColorRgba(34, 197, 94, 255),
            EntityKind.Npc => new ColorRgba(234, 179, 8, 255),
            EntityKind.Monster or EntityKind.Projectile or EntityKind.LootDrop or _ =>
                r.CurrentHealth > r.MaxHealth * 0.45f ? new ColorRgba(225, 29, 72, 255) : new ColorRgba(249, 115, 22, 255),
        };
        plate.Diamonds = plate.Tier switch
        {
            NameplateTier.Full => 1,
            NameplateTier.Named => NameplateStyle.Diamonds(r.Rank),
            NameplateTier.Pip or NameplateTier.SmallBar or NameplateTier.Tag or _ => 0,
        };
        if (plate.Tier is NameplateTier.Pip or NameplateTier.SmallBar)
        {
            return;
        }

        plate.NameFont = plate.Tier switch
        {
            NameplateTier.Named => fontSet?.Caption ?? font,
            NameplateTier.Full when boss => fontSet?.Display ?? font,
            NameplateTier.Full or NameplateTier.Tag or NameplateTier.Pip or NameplateTier.SmallBar or _ => font,
        };
        plate.RealmFont = fontSet?.Caption ?? font;

        bool isPlayer = r.Kind == EntityKind.Player;
        PowerRealmTierConfig? realm = isPlayer ? progression?.PowerRealms.Resolve(r.Power) : null;
        bool nearForge = r.Kind == EntityKind.Npc && distSq <= (StationReach.NpcPx * StationReach.NpcPx) &&
            (world.GetNpcCapabilities(r.ArchetypeId) & NpcCapabilities.ForgeArtisan) != 0;
        NameplateTitleKey key = new(
            r.Kind,
            r.Name,
            isPlayer ? world.GetGuildTag(r.Name) : string.Empty,
            isPlayer ? world.GetPlayerTitle(r.Name) : string.Empty,
            realm?.Code ?? "forsaken_stray",
            plate.Tier == NameplateTier.Full ? r.Level : (ushort)0,
            nearForge,
            showRealmTitles,
            GameText.Current.Version);
        plate.Title = _titles.Get(r.NetworkId, in key, plate.NameFont, plate.RealmFont);
        plate.RealmColor = PowerRealmPalette.Accent(realm?.Tier ?? 1);
        plate.LevelColor = NameplateStyle.LevelColor(r.Level, heroLevel);
        plate.NameColor = r.Kind switch
        {
            EntityKind.Monster => r.Rank == MonsterRank.Normal ? NameplateStyle.Name : UiPalette.ResolveMonsterRankAppearance(r.Rank).Accent,
            EntityKind.Npc => NameplateStyle.Villager,
            EntityKind.Pet => NameplateStyle.Pet,
            EntityKind.Player or EntityKind.Projectile or EntityKind.LootDrop or _ => NameplateStyle.Player,
        };
    }

    private void LayoutLocal(
        IWorldReadModel world,
        IVectorArtLibrary? art,
        CameraRig2D cameraRig,
        BitmapFont font,
        GameFontSet? fontSet,
        ProgressionConfig? progression,
        int viewportWidth,
        int viewportHeight)
    {
        Vector2 playerPos = world.LocalPlayerInterpolatedPosition;
        float height = art is not null && CharacterLookResolver.TryResolve(art, world.Races.Current, world.LocalPlayerLook, out CompiledVectorRig? rig, out _) && rig is not null
            ? rig.WorldHeight
            : 36f;
        ItemSlot held = world.SelectedHotbarSlot < PlayerInventoryLayout.HotbarCount
            ? world.GetInventorySlot(world.SelectedHotbarSlot)
            : ItemSlot.Empty;
        float saddle = MountRenderer.LiftOf(world, held.ItemId, WorldActorRenderer.ResolveLocalStatusVisuals(world).VisualEffects, playerPos);
        Vector2 crown = new(playerPos.X, playerPos.Y + 7f - height - saddle - 4f);
        Vector2 head = cameraRig.Camera.WorldToScreen(in crown);
        if (head.X < -90f || head.X > viewportWidth + 90f || head.Y < -70f || head.Y > viewportHeight + 70f)
        {
            return;
        }

        PowerRealmTierConfig? realm = progression?.PowerRealms.Resolve(world.LocalPlayerPower);
        BitmapFont realmFont = fontSet?.Caption ?? font;
        NameplateTitleKey key = new(
            EntityKind.Player,
            world.ActiveCharacterName,
            string.Empty,
            world.Achievements.TitleId,
            realm?.Code ?? "forsaken_stray",
            0,
            false,
            true,
            GameText.Current.Version);
        Plate plate = new()
        {
            Id = LocalPlateId,
            Tier = NameplateTier.Tag,
            Wanted = true,
            CentreX = MathF.Floor(head.X),
            Bottom = MathF.Floor(head.Y),
            NameFont = font,
            RealmFont = realmFont,
            Title = _titles.Get(LocalPlateId, in key, font, realmFont),
            NameColor = NameplateStyle.Name,
            RealmColor = PowerRealmPalette.Accent(realm?.Tier ?? 1),
        };
        this.Place(in plate, PlatePriority.Player, 0f);
    }

    // The room a plate takes: its rows from the bottom up.
    private void Place(in Plate plate, PlatePriority priority, float distSq)
    {
        float width = plate.BarWidth > 0f ? plate.BarWidth + (plate.Diamonds * DiamondStep * 2f) + 3f : 0f;
        float height = plate.BarWidth > 0f ? plate.BarHeight + 2f : 0f;
        if (plate.Title is { } title)
        {
            width = MathF.Max(width, MathF.Max(NameRowWidth(title), title.RealmWidth) + (QuadPad * 2f));
            height += title.LineHeight + title.RealmHeight + (plate.BarWidth > 0f ? RowGap - 1f : 0f);
        }

        if (plate.Tier == NameplateTier.Pip)
        {
            width = height = PipSize + 4f;
        }

        RectangleF rect = new(MathF.Floor(plate.CentreX - (width * 0.5f)), plate.Bottom - height, width, height);
        int slot = _placement.Add(in rect, priority, distSq);
        if (slot >= 0)
        {
            _plates[slot] = plate;
        }
    }

    private static void DrawBar(GeometryBatch batch, in Plate plate, float top, float animTime, bool reduceFlashes)
    {
        float width = plate.BarWidth;
        float height = plate.BarHeight;
        float alpha = plate.Alpha;
        float x = MathF.Floor(plate.CentreX - (width * 0.5f));
        float pulse = reduceFlashes ? 1f : MathF.Abs(MathF.Sin(animTime * 18f));
        ColorRgba border = plate.Attacking
            ? new ColorRgba(248, 113, 113, (byte)(180 + (75 * pulse)))
            : new ColorRgba(8, 12, 20, 240);

        batch.FillRectangle(new RectangleF(x - 1f, top - 1f, width + 2f, height + 2f), NameplateStyle.Fade(border, alpha));
        batch.FillRectangle(new RectangleF(x, top, width, height), NameplateStyle.Fade(new ColorRgba(22, 30, 46, 240), alpha));

        // White-amber ghost damage trail smoothly catching up to actual HP
        float ghost = width * plate.Ghost;
        if (ghost > 0.5f)
        {
            batch.FillRectangle(new RectangleF(x, top, ghost, height), NameplateStyle.Fade(new ColorRgba(253, 224, 71, 215), alpha));
        }

        float fill = width * plate.Health;
        if (fill > 0.5f)
        {
            batch.FillRectangle(new RectangleF(x, top, fill, height), NameplateStyle.Fade(plate.Fill, alpha));
            batch.FillRectangle(new RectangleF(x, top, fill, 2f), NameplateStyle.Fade(new ColorRgba(255, 255, 255, 85), alpha));
        }

        if (plate.Tier == NameplateTier.Full)
        {
            for (int segment = 1; segment <= 3; segment++)
            {
                float tick = MathF.Floor(x + (width * segment * 0.25f));
                batch.FillRectangle(new RectangleF(tick, top, 1f, height), NameplateStyle.Fade(new ColorRgba(8, 12, 20, 150), alpha));
            }
        }

        for (int i = 0; i < plate.Diamonds; i++)
        {
            Vector2 centre = new(x - 6f - (i * DiamondStep), top + MathF.Floor(height * 0.5f));
            NameplateStyle.DrawDiamond(batch, centre, 6f, plate.Accent, alpha);
        }
    }

    private static ColorRgba ResolveAccent(in RemoteEntityView remote, IVectorArtLibrary? art)
    {
        if (remote.Kind == EntityKind.Monster)
        {
            return UiPalette.ResolveMonsterRankAppearance(remote.Rank).Accent;
        }

        return art is not null && remote.Kind == EntityKind.Npc && art.TryGetNpc(remote.ArchetypeId, out CompiledVectorRig? nr)
            ? nr.AccentColor
            : new ColorRgba(250, 204, 21, 255);
    }
}

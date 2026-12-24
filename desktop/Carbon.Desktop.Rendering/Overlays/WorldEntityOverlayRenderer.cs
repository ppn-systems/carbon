// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Numerics;
using System.Runtime.InteropServices;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Desktop.Rendering.World.Actors;
using Carbon.Contracts.Entities;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Rendering.Atmospherics;
using Carbon.Desktop.Rendering.Camera;
using Carbon.Desktop.Rendering.Feedback;
using Carbon.Desktop.Ui.Fonts;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Animation;
using Carbon.Desktop.VectorArt.Characters;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Progression.Races;
using Carbon.Maps.Building;
using Carbon.Desktop.Rendering.World.Terrain;
using Carbon.Progression.Actors;

namespace Carbon.Desktop.Rendering.Overlays;

/// <summary>
/// Screen-space overhead overlay renderer for monster/NPC/player health plates (with smooth ghost-damage trails
/// and rank badges), compact entity namepills, prop durability meters, and floating combat numbers (SRP).
/// </summary>
internal sealed class WorldEntityOverlayRenderer
{
    private const float NameplateRadiusSq = 380f * 380f;
    private const float DarkNameplateMinRadius = 135f;
    private const int MaxCachedTitles = 512;

    private readonly Dictionary<ulong, CachedTitle> _titleCache = new();
    private string _localRawName = string.Empty;
    private string _localTitleId = string.Empty;
    private byte _localRealmTier;
    private int _localLocaleVersion = -1;
    private string _localFormatted = string.Empty;
    private string _localRealmFormatted = string.Empty;
    private BitmapFont? _localWidthFont;
    private float _localMeasuredWidth;
    private BitmapFont? _localRealmWidthFont;
    private float _localRealmMeasuredWidth;
    private float _localRealmScale;

    private struct CachedTitle
    {
        public string RawName;
        public string GuildTag;
        public string TitleId;
        public string Formatted;
        public string FormattedRealm;
        public BitmapFont? WidthFont;
        public float MeasuredWidth;
        public BitmapFont? RealmFont;
        public float RealmMeasuredWidth;
        public float RealmScale;
        public int LocaleVersion;
        public ushort Level;
        public byte RealmTier;
        public bool ShowRealmTitle;
        public MonsterRank Rank;
        public EntityKind Kind;
        public bool IsNearForge;
    }

    public void DrawGeometry(
        GeometryBatch batch,
        IWorldReadModel world,
        IVectorArtLibrary? art,
        CombatFeedbackTracker feedback,
        CameraRig2D cameraRig,
        ReadOnlySpan<DamagedPropOverlayMarker> damagedProps,
        BitmapFont font,
        int viewportWidth,
        int viewportHeight,
        float animTime,
        float nightDarkness = 0f,
        ReadOnlySpan<PointLight> lights = default,
        bool showRealmTitles = true,
        BuildingGrid? buildings = null,
        RoofRenderer? interiorRoofs = null,
        int activeBuilding = -1)
    {
        Vector2 playerPos = world.LocalPlayerInterpolatedPosition;
        bool filterExterior = activeBuilding >= 0 && interiorRoofs is not null && buildings is not null;

        // 1. Prop durability bars (46x6px beveled with smooth fade-out)
        for (int i = 0; i < damagedProps.Length; i++)
        {
            ref readonly DamagedPropOverlayMarker pm = ref damagedProps[i];
            if (pm.Alpha <= 0.02f || (filterExterior && !interiorRoofs!.IsWorldPositionInBuilding(buildings!, pm.WorldPos, activeBuilding)))
            {
                continue;
            }

            Vector2 pmWorld = pm.WorldPos;
            Vector2 screenPt = cameraRig.Camera.WorldToScreen(in pmWorld);
            if (screenPt.X < -40f || screenPt.X > viewportWidth + 40f || screenPt.Y < -20f || screenPt.Y > viewportHeight + 20f)
            {
                continue;
            }

            byte aBg = (byte)Math.Clamp(pm.Alpha * 235f, 0f, 235f);
            byte aFill = (byte)Math.Clamp(pm.Alpha * 255f, 0f, 255f);
            float frac = Math.Clamp(pm.Current / MathF.Max(1f, pm.Max), 0f, 1f);
            const float barW = 46f;
            const float barH = 6f;
            float bx = MathF.Floor(screenPt.X - (barW * 0.5f));
            float by = MathF.Floor(screenPt.Y);
            batch.FillRectangle(new RectangleF(bx - 1f, by - 1f, barW + 2f, barH + 2f), new ColorRgba(8, 12, 20, aBg));
            ColorRgba fill = pm.IsMineral
                ? new ColorRgba(245, 158, 11, aFill)
                : new ColorRgba(74, 222, 128, aFill);
            if (frac > 0.01f)
            {
                batch.FillRectangle(new RectangleF(bx, by, barW * frac, barH), fill);
                batch.FillRectangle(new RectangleF(bx, by, barW * frac, 1.5f), new ColorRgba(255, 255, 255, (byte)(pm.Alpha * 70f)));
            }
        }

        // 2. Monster / NPC / Remote Player proportional overhead plates & ground loot labels
        Span<char> lootBuf = stackalloc char[128];
        IReadOnlyList<RemoteEntityView> remotes = world.RemoteEntities;
        for (int i = 0; i < remotes.Count; i++)
        {
            RemoteEntityView r = remotes[i];
            if (r.Kind == EntityKind.Projectile || (filterExterior && !interiorRoofs!.IsWorldPositionInBuilding(buildings!, r.Position, activeBuilding)))
            {
                continue;
            }

            float distSq = Vector2.DistanceSquared(playerPos, r.Position);
            if (r.Kind == EntityKind.LootDrop)
            {
                if (distSq <= (175f * 175f) && !string.IsNullOrEmpty(r.Name))
                {
                    Vector2 lootWorld = r.Position;
                    Vector2 lootScreen = cameraRig.Camera.WorldToScreen(in lootWorld);
                    ReadOnlySpan<char> lootLabel = FormatLootLabel(in r, lootBuf);
                    TextMeasureOutcome lSize = font.MeasureString(lootLabel, TextLayoutOptions.Default, 1f);
                    float lpW = lSize.Width + 10f;
                    batch.FillRectangle(new RectangleF(MathF.Floor(lootScreen.X - (lpW * 0.5f)), MathF.Floor(lootScreen.Y - 30f), lpW, 18f), new ColorRgba(10, 13, 20, 200));
                }

                continue;
            }

            if (distSq > NameplateRadiusSq || !ShouldShowMonsterOverlay(in r, distSq, nightDarkness, lights))
            {
                continue;
            }

            Vector2 crownWorld = ResolveHeadCrownWorld(in r, art, world);

            Vector2 screenPt = cameraRig.Camera.WorldToScreen(in crownWorld);
            if (screenPt.X < -90f || screenPt.X > viewportWidth + 90f || screenPt.Y < -70f || screenPt.Y > viewportHeight + 70f)
            {
                continue;
            }

            float barTopY = MathF.Floor(screenPt.Y - 10f);
            bool showBar = r.MaxHealth > 0f && (r.Kind == EntityKind.Monster || r.CurrentHealth < r.MaxHealth - 0.5f);

            if (showBar)
            {
                float barW = r.MaxHealth >= 120f ? 76f : 68f;
                const float barH = 9f;
                float bx = MathF.Floor(screenPt.X - (barW * 0.5f));
                float ratio = Math.Clamp(r.CurrentHealth / r.MaxHealth, 0f, 1f);
                float ghostRatio = feedback.GetEntityGhostRatio(r.NetworkId, r.CurrentHealth, r.MaxHealth);

                bool isAttacking = r.AttackAnimRemaining > 0f;
                ColorRgba outerBorder = isAttacking
                    ? new ColorRgba(248, 113, 113, (byte)(180 + (75 * MathF.Abs(MathF.Sin(animTime * 18f)))))
                    : new ColorRgba(8, 12, 20, 240);

                batch.FillRectangle(new RectangleF(bx - 1.5f, barTopY - 1.5f, barW + 3f, barH + 3f), outerBorder);
                batch.FillRectangle(new RectangleF(bx, barTopY, barW, barH), new ColorRgba(22, 30, 46, 240));

                // White-amber ghost damage trail smoothly catching up to actual HP
                float ghostW = barW * ghostRatio;
                if (ghostW > 0.5f)
                {
                    batch.FillRectangle(new RectangleF(bx, barTopY, ghostW, barH), new ColorRgba(253, 224, 71, 215));
                }

                ColorRgba fillColor = r.Kind == EntityKind.Player
                    ? new ColorRgba(34, 197, 94, 255)
                    : r.Kind == EntityKind.Npc
                        ? new ColorRgba(234, 179, 8, 255)
                        : ratio > 0.45f
                            ? new ColorRgba(225, 29, 72, 255)
                            : new ColorRgba(249, 115, 22, 255);
                float fillW = barW * ratio;
                if (fillW > 0.5f)
                {
                    batch.FillRectangle(new RectangleF(bx, barTopY, fillW, barH), fillColor);
                    batch.FillRectangle(new RectangleF(bx, barTopY, fillW, 2.2f), new ColorRgba(255, 255, 255, 85));
                }

                for (int seg = 1; seg <= 3; seg++)
                {
                    float tx = MathF.Floor(bx + (barW * (seg * 0.25f)));
                    batch.FillRectangle(new RectangleF(tx, barTopY, 1f, barH), new ColorRgba(8, 12, 20, 150));
                }

                // Rank / category diamond pip anchored neatly left of the bar
                Vector2 pipCenter = new(bx - 6f, barTopY + (barH * 0.5f));
                DrawRankDiamond(batch, pipCenter, ResolveEntityAccent(in r, art));
            }

            if (!string.IsNullOrEmpty(r.Name) && r.Kind != EntityKind.Player)
            {
                (byte realmTier, string realmCode) = ResolvePlayerRealm(world, in r);
                float labelWidth = this.GetDisplayTitleLayout(in r, distSq, world, font, font, 1f, realmTier, realmCode, showRealmTitles, out _, out _, out _);
                float pillW = labelWidth + 12f;
                float pillX = MathF.Floor(screenPt.X - (pillW * 0.5f));
                float pillY = showBar ? barTopY - 21f : MathF.Floor(screenPt.Y - 19f);
                batch.FillRectangle(new RectangleF(pillX, pillY, pillW, 18f), new ColorRgba(10, 13, 20, 185));
            }
        }
    }

    public void DrawText(
        SpriteBatch spriteBatch,
        BitmapFont font,
        IWorldReadModel world,
        IVectorArtLibrary? art,
        CombatFeedbackTracker feedback,
        CameraRig2D cameraRig,
        int viewportWidth,
        int viewportHeight,
        bool showCombatNumbers = true,
        GameFontSet? fontSet = null,
        float nightDarkness = 0f,
        ReadOnlySpan<PointLight> lights = default,
        bool showRealmTitles = true,
        BuildingGrid? buildings = null,
        RoofRenderer? interiorRoofs = null,
        int activeBuilding = -1)
    {
        ColorRgba outline = new(10, 12, 18, 255);
        Vector2 playerPos = world.LocalPlayerInterpolatedPosition;
        bool filterExterior = activeBuilding >= 0 && interiorRoofs is not null && buildings is not null;
        Span<char> lootBuf = stackalloc char[128];
        IReadOnlyList<RemoteEntityView> remotes = world.RemoteEntities;

        for (int i = 0; i < remotes.Count; i++)
        {
            RemoteEntityView r = remotes[i];
            if (r.Kind == EntityKind.Projectile || (filterExterior && !interiorRoofs!.IsWorldPositionInBuilding(buildings!, r.Position, activeBuilding)))
            {
                continue;
            }

            float distSq = Vector2.DistanceSquared(playerPos, r.Position);
            if (r.Kind == EntityKind.LootDrop)
            {
                if (!string.IsNullOrEmpty(r.Name) && distSq <= (175f * 175f))
                {
                    Vector2 lootWorld = r.Position;
                    Vector2 lootScreen = cameraRig.Camera.WorldToScreen(in lootWorld);
                    ReadOnlySpan<char> lootLabel = FormatLootLabel(in r, lootBuf);
                    BitmapFont lootFont = r.WeaponUpgradeLevel > 0 ? (fontSet?.Arcane ?? font) : font;
                    TextMeasureOutcome lSize = lootFont.MeasureString(lootLabel, TextLayoutOptions.Default, 1f);
                    ColorRgba lootCol = r.WeaponUpgradeLevel > 0 ? UiPalette.LootEnhancedName : UiPalette.LootName;
                    spriteBatch.DrawOutlinedString(lootFont, lootLabel, new Vector2(MathF.Floor(lootScreen.X - (lSize.Width * 0.5f)), MathF.Floor(lootScreen.Y - 29f)), lootCol, outline, 1, 1f);
                }

                continue;
            }

            if (string.IsNullOrEmpty(r.Name) || distSq > NameplateRadiusSq || !ShouldShowMonsterOverlay(in r, distSq, nightDarkness, lights))
            {
                continue;
            }

            Vector2 crownWorld = ResolveHeadCrownWorld(in r, art, world);
            Vector2 screenPt = cameraRig.Camera.WorldToScreen(in crownWorld);
            if (screenPt.X < -90f || screenPt.X > viewportWidth + 90f || screenPt.Y < -70f || screenPt.Y > viewportHeight + 70f)
            {
                continue;
            }

            bool showBar = r.MaxHealth > 0f && (r.Kind == EntityKind.Monster || r.CurrentHealth < r.MaxHealth - 0.5f);
            float nameY = showBar
                ? MathF.Floor(screenPt.Y - 30f)
                : MathF.Floor(screenPt.Y - 18f);

            byte realmTier = 1;
            string realmCode = "forsaken_stray";
            if (r.Kind == EntityKind.Player && world.Progression?.Current?.PowerRealms.Resolve(r.Power) is { } realm)
            {
                realmTier = realm.Tier;
                realmCode = realm.Code;
            }

            ColorRgba labelColor = r.Kind == EntityKind.Monster
                ? (r.Rank != MonsterRank.Normal ? UiPalette.ResolveMonsterRankAppearance(r.Rank).Accent : new ColorRgba(254, 215, 215, 255))
                : r.Kind == EntityKind.Npc
                    ? new ColorRgba(253, 224, 71, 255)
                    : r.Kind == EntityKind.Pet ? new ColorRgba(153, 246, 228, 255) : new ColorRgba(110, 231, 183, 255);
            BitmapFont nameFont = r.Kind == EntityKind.Monster && r.Rank == MonsterRank.Boss
                ? (fontSet?.Display ?? font)
                : font;
            BitmapFont realmFont = fontSet?.Caption ?? font;
            float realmScale = fontSet is not null ? 1f : 0.80f;
            float labelWidth = this.GetDisplayTitleLayout(
                in r, distSq, world, nameFont, realmFont, realmScale, realmTier, realmCode, showRealmTitles,
                out string displayName, out string realmBadge, out float realmWidth);
            if (showRealmTitles && r.Kind == EntityKind.Player && !string.IsNullOrEmpty(realmBadge))
            {
                Vector2 realmPos = new(MathF.Floor(screenPt.X - (realmWidth * 0.5f)), nameY - 14f);
                spriteBatch.DrawOutlinedString(realmFont, realmBadge, realmPos, PowerRealmPalette.Accent(realmTier), outline, 1, realmScale);
            }

            Vector2 labelPos = new(MathF.Floor(screenPt.X - (labelWidth * 0.5f)), nameY);
            spriteBatch.DrawOutlinedString(nameFont, displayName, labelPos, labelColor, outline, 1, 1f);
        }

        if (showRealmTitles && world.LocalPlayerHealth > 0f && !string.IsNullOrWhiteSpace(world.ActiveCharacterName))
        {
            Carbon.Progression.Config.PowerRealmTierConfig? localRealm = world.Progression?.Current?.PowerRealms.Resolve(world.LocalPlayerPower);
            byte localTier = localRealm?.Tier ?? 1;
            string localCode = localRealm?.Code ?? "forsaken_stray";
            float localHeight = ResolveLocalPlayerWorldHeight(art, world.Races.Current, world.LocalPlayerLook);
            ItemSlot held = world.SelectedHotbarSlot < PlayerInventoryLayout.HotbarCount
                ? world.GetInventorySlot(world.SelectedHotbarSlot)
                : ItemSlot.Empty;
            float saddle = MountRenderer.LiftOf(world, held.ItemId, WorldActorRenderer.ResolveLocalStatusVisuals(world).VisualEffects, playerPos);
            Vector2 localCrown = new(playerPos.X, playerPos.Y + 7f - localHeight - saddle - 4f);
            Vector2 localScreen = cameraRig.Camera.WorldToScreen(in localCrown);
            if (localScreen.X >= -90f && localScreen.X <= viewportWidth + 90f && localScreen.Y >= -70f && localScreen.Y <= viewportHeight + 70f)
            {
                BitmapFont localRealmFont = fontSet?.Caption ?? font;
                float localRealmScale = fontSet is not null ? 1f : 0.80f;
                float localNameW = this.GetLocalTitleLayout(
                    world.ActiveCharacterName, localTier, localCode, world.Achievements.TitleId, font, localRealmFont, localRealmScale,
                    out string localName, out string localRealmBadge, out float localRealmW);
                Vector2 localRealmPos = new(MathF.Floor(localScreen.X - (localRealmW * 0.5f)), MathF.Floor(localScreen.Y - 30f));
                spriteBatch.DrawOutlinedString(localRealmFont, localRealmBadge, localRealmPos, PowerRealmPalette.Accent(localTier), outline, 1, localRealmScale);
                Vector2 localNamePos = new(MathF.Floor(localScreen.X - (localNameW * 0.5f)), MathF.Floor(localScreen.Y - 16f));
                spriteBatch.DrawOutlinedString(font, localName, localNamePos, new ColorRgba(236, 242, 250, 255), outline, 1, 1f);
            }
        }

        if (!showCombatNumbers)
        {
            return;
        }

        BitmapFont combatNumFont = fontSet?.Numeric ?? font;
        IReadOnlyList<FloatingCombatText> floating = feedback.FloatingTexts;
        for (int i = 0; i < floating.Count; i++)
        {
            FloatingCombatText ft = floating[i];
            Vector2 ftWorld = ft.Position;
            Vector2 screenFt = cameraRig.Camera.WorldToScreen(in ftWorld);
            byte alpha = (byte)(Math.Clamp(ft.RemainingSeconds / 0.95f, 0f, 1f) * 255f);
            ColorRgba tint = new(ft.Color.R, ft.Color.G, ft.Color.B, alpha);
            ColorRgba fadeOutline = new(10, 12, 18, alpha);
            TextMeasureOutcome ftSize = combatNumFont.MeasureString(ft.Text, TextLayoutOptions.Default, ft.Scale);
            Vector2 pos = new(MathF.Floor(screenFt.X - (ftSize.Width * 0.5f)), MathF.Floor(screenFt.Y));
            spriteBatch.DrawOutlinedString(combatNumFont, ft.Text, pos, tint, fadeOutline, 1, ft.Scale);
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

    private static ColorRgba ResolveEntityAccent(in RemoteEntityView remote, IVectorArtLibrary? art)
    {
        if (remote.Kind == EntityKind.Monster && remote.Rank != MonsterRank.Normal)
        {
            return UiPalette.ResolveMonsterRankAppearance(remote.Rank).Accent;
        }

        if (art is not null)
        {
            if (remote.Kind is EntityKind.Monster or EntityKind.Pet && art.TryGetMonster(remote.ArchetypeId, out CompiledVectorRig? mr))
            {
                return mr.AccentColor;
            }

            if (remote.Kind == EntityKind.Npc && art.TryGetNpc(remote.ArchetypeId, out CompiledVectorRig? nr))
            {
                return nr.AccentColor;
            }
        }

        return remote.Kind == EntityKind.Npc
            ? new ColorRgba(250, 204, 21, 255)
            : new ColorRgba(248, 113, 113, 255);
    }

    private static void DrawRankDiamond(GeometryBatch batch, Vector2 center, ColorRgba fill)
    {
        Span<Vector2> outer =
        [
            new(center.X, center.Y - 4.5f),
            new(center.X + 4.5f, center.Y),
            new(center.X, center.Y + 4.5f),
            new(center.X - 4.5f, center.Y),
        ];
        batch.FillConvexPolygon(outer, new ColorRgba(10, 14, 24, 245));

        Span<Vector2> inner =
        [
            new(center.X, center.Y - 3.0f),
            new(center.X + 3.0f, center.Y),
            new(center.X, center.Y + 3.0f),
            new(center.X - 3.0f, center.Y),
        ];
        batch.FillConvexPolygon(inner, fill);
    }

    private static (byte Tier, string Code) ResolvePlayerRealm(IWorldReadModel world, in RemoteEntityView r)
    {
        if (r.Kind == EntityKind.Player && world.Progression?.Current?.PowerRealms.Resolve(r.Power) is { } realm)
        {
            return (realm.Tier, realm.Code);
        }

        return (1, "forsaken_stray");
    }

    private static float ResolveLocalPlayerWorldHeight(IVectorArtLibrary? art, RaceCatalog? races, Carbon.Contracts.Identity.CharacterLook look) =>
        art is not null && CharacterLookResolver.TryResolve(art, races, look, out CompiledVectorRig? lrig, out _) && lrig is not null
            ? lrig.WorldHeight
            : 36f;

    private float GetLocalTitleLayout(
        string rawName,
        byte realmTier,
        string realmCode,
        string titleId,
        BitmapFont font,
        BitmapFont realmFont,
        float realmScale,
        out string displayName,
        out string realmBadge,
        out float realmWidth)
    {
        int localeVersion = GameText.Current.Version;
        if (_localLocaleVersion == localeVersion &&
            _localRealmTier == realmTier &&
            string.Equals(_localRawName, rawName, StringComparison.Ordinal) &&
            string.Equals(_localTitleId, titleId, StringComparison.Ordinal))
        {
            displayName = _localFormatted;
            realmBadge = _localRealmFormatted;

            if (!ReferenceEquals(_localWidthFont, font))
            {
                _localMeasuredWidth = font.MeasureString(displayName, TextLayoutOptions.Default, 1f).Width;
                _localWidthFont = font;
            }

            if (!ReferenceEquals(_localRealmWidthFont, realmFont) || MathF.Abs(_localRealmScale - realmScale) > 0.001f)
            {
                _localRealmMeasuredWidth = realmFont.MeasureString(realmBadge, TextLayoutOptions.Default, realmScale).Width;
                _localRealmWidthFont = realmFont;
                _localRealmScale = realmScale;
            }

            realmWidth = _localRealmMeasuredWidth;
            return _localMeasuredWidth;
        }

        string realmName = TitleLine(titleId, realmCode);
        _localTitleId = titleId;
        _localFormatted = rawName;
        _localRealmFormatted = GameText.Format("hud.nameplate.realm_badge", new TextArg("realm", realmName));
        _localRawName = rawName;
        _localRealmTier = realmTier;
        _localLocaleVersion = localeVersion;
        _localWidthFont = font;
        _localMeasuredWidth = font.MeasureString(_localFormatted, TextLayoutOptions.Default, 1f).Width;
        _localRealmWidthFont = realmFont;
        _localRealmScale = realmScale;
        _localRealmMeasuredWidth = realmFont.MeasureString(_localRealmFormatted, TextLayoutOptions.Default, realmScale).Width;
        displayName = _localFormatted;
        realmBadge = _localRealmFormatted;
        realmWidth = _localRealmMeasuredWidth;
        return _localMeasuredWidth;
    }

    private float GetDisplayTitleLayout(
        in RemoteEntityView r,
        float distSq,
        IWorldReadModel world,
        BitmapFont font,
        BitmapFont realmFont,
        float realmScale,
        byte realmTier,
        string realmCode,
        bool showRealmTitles,
        out string displayName,
        out string realmBadge,
        out float realmWidth)
    {
        bool isNearForge = r.Kind == EntityKind.Npc && distSq <= (StationReach.NpcPx * StationReach.NpcPx) &&
            (world.GetNpcCapabilities(r.ArchetypeId) & NpcCapabilities.ForgeArtisan) != 0;
        string tag = r.Kind == EntityKind.Player ? world.GetGuildTag(r.Name) : string.Empty;
        string titleId = r.Kind == EntityKind.Player ? world.GetPlayerTitle(r.Name) : string.Empty;
        int localeVersion = GameText.Current.Version;

        if (_titleCache.Count > MaxCachedTitles)
        {
            _titleCache.Clear();
        }

        ref CachedTitle entry = ref CollectionsMarshal.GetValueRefOrAddDefault(_titleCache, r.NetworkId, out bool exists);
        if (exists &&
            entry.LocaleVersion == localeVersion &&
            entry.Kind == r.Kind &&
            entry.Level == r.Level &&
            entry.RealmTier == realmTier &&
            entry.ShowRealmTitle == showRealmTitles &&
            entry.Rank == r.Rank &&
            entry.IsNearForge == isNearForge &&
            string.Equals(entry.RawName, r.Name, StringComparison.Ordinal) &&
            string.Equals(entry.GuildTag, tag, StringComparison.Ordinal) &&
            string.Equals(entry.TitleId, titleId, StringComparison.Ordinal))
        {
            displayName = entry.Formatted;
            realmBadge = entry.FormattedRealm;

            if (!ReferenceEquals(entry.WidthFont, font))
            {
                entry.WidthFont = font;
                entry.MeasuredWidth = font.MeasureString(displayName, TextLayoutOptions.Default, 1f).Width;
            }

            if (!string.IsNullOrEmpty(realmBadge) &&
                (!ReferenceEquals(entry.RealmFont, realmFont) || MathF.Abs(entry.RealmScale - realmScale) > 0.001f))
            {
                entry.RealmFont = realmFont;
                entry.RealmScale = realmScale;
                entry.RealmMeasuredWidth = realmFont.MeasureString(realmBadge, TextLayoutOptions.Default, realmScale).Width;
            }

            realmWidth = entry.RealmMeasuredWidth;
            return entry.MeasuredWidth;
        }

        string formatted = BuildDisplayTitle(in r, isNearForge, tag);
        string formattedRealm = r.Kind == EntityKind.Player && showRealmTitles
            ? GameText.Format("hud.nameplate.realm_badge", new TextArg("realm", TitleLine(titleId, realmCode)))
            : string.Empty;
        float width = font.MeasureString(formatted, TextLayoutOptions.Default, 1f).Width;
        float rWidth = string.IsNullOrEmpty(formattedRealm)
            ? 0f
            : realmFont.MeasureString(formattedRealm, TextLayoutOptions.Default, realmScale).Width;
        entry = new CachedTitle
        {
            RawName = r.Name,
            GuildTag = tag,
            TitleId = titleId,
            Formatted = formatted,
            FormattedRealm = formattedRealm,
            WidthFont = font,
            MeasuredWidth = width,
            RealmFont = realmFont,
            RealmMeasuredWidth = rWidth,
            RealmScale = realmScale,
            LocaleVersion = localeVersion,
            Level = r.Level,
            RealmTier = realmTier,
            ShowRealmTitle = showRealmTitles,
            Rank = r.Rank,
            Kind = r.Kind,
            IsNearForge = isNearForge,
        };
        displayName = formatted;
        realmBadge = formattedRealm;
        realmWidth = rWidth;
        return width;
    }

    // ADR-108 D4: a chosen title takes the realm line.
    private static string TitleLine(string titleId, string realmCode) =>
        titleId.Length > 0 ? GameText.Get("title." + titleId) : GameText.PowerRealmName(realmCode);

    private static string BuildDisplayTitle(in RemoteEntityView r, bool isNearForge, string tag)
    {
        // Near a forge artisan (the village blacksmith too), U opens the forge (ADR-024). What E does is shown by the
        // interact prompt over its one target, not on name tags (InteractionController).
        if (isNearForge)
        {
            return GameText.Format("hud.nameplate.forge", new TextArg("name", r.Name));
        }

        if (r.Kind == EntityKind.Monster)
        {
            string baseTitle = r.Level > 0
                ? GameText.Format("hud.nameplate.level", new TextArg("level", r.Level), new TextArg("name", r.Name))
                : r.Name;
            string rankKey = UiPalette.ResolveMonsterRankAppearance(r.Rank).TitleKey;
            return !string.IsNullOrEmpty(rankKey) && GameText.Current.TryGet(rankKey, out string rankBadge)
                ? $"[{rankBadge}] {baseTitle}"
                : baseTitle;
        }

        // ADR-060: a guild member's tag goes before the name.
        return tag.Length > 0 ? $"[{tag}] {r.Name}" : r.Name;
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

    private static ReadOnlySpan<char> FormatLootLabel(in RemoteEntityView r, Span<char> buffer)
    {
        if (r.WeaponUpgradeLevel > 0)
        {
            if (buffer.Length > 2 &&
                r.WeaponUpgradeLevel.TryFormat(buffer[1..], out int digits, provider: CultureInfo.InvariantCulture) &&
                1 + digits + 1 + r.Name.Length <= buffer.Length)
            {
                buffer[0] = '+';
                int pos = 1 + digits;
                buffer[pos++] = ' ';
                r.Name.AsSpan().CopyTo(buffer[pos..]);
                return buffer[..(pos + r.Name.Length)];
            }

            return $"+{r.WeaponUpgradeLevel} {r.Name}";
        }

        if (r.LootCount > 1)
        {
            if (r.Name.Length + 2 < buffer.Length)
            {
                r.Name.AsSpan().CopyTo(buffer);
                int pos = r.Name.Length;
                buffer[pos++] = ' ';
                buffer[pos++] = 'x';
                if (r.LootCount.TryFormat(buffer[pos..], out int digits, provider: CultureInfo.InvariantCulture))
                {
                    return buffer[..(pos + digits)];
                }
            }

            return $"{r.Name} x{r.LootCount}";
        }

        return r.Name.AsSpan();
    }
}

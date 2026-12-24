// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Entities;
using Carbon.Desktop.Abstractions.Hud;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Abstractions.World.Parties;
using Carbon.Desktop.Abstractions.World.Pets;
using Carbon.Desktop.Hud.Party;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Animation;
using Carbon.Desktop.VectorArt.Characters;
using Carbon.Desktop.VectorArt.Rendering;
using Carbon.Graphics.Animation.Directions;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Hud.Pets;

/// <summary>
/// The small frame of the active pet (ADR-104), under the player target card: its portrait, level, health and food, where
/// it is, and an arrow toward what its trait has found.
/// </summary>
internal sealed class PetFrameWidget
{
    public const float Width = 232f;
    public const float Height = 58f;

    private const float Left = 8f;

    private readonly CachedText _label = new();
    private uint _seen;
    private string _title = string.Empty;

    /// <summary>Gets whether there is a pet to show.</summary>
    public static bool IsShown(PetView pets)
    {
        ArgumentNullException.ThrowIfNull(pets);
        return pets.ActiveSlot >= 0 && pets.ActiveSlot < pets.Slots.Count;
    }

    public static RectangleF Rect(float top) => new(Left, top, Width, Height);

    /// <summary>
    /// Gets where the frame starts: at <paramref name="margin"/>, or under the party frame when it would lie on it.
    /// </summary>
    internal static float Top(float margin, PartyView? party)
    {
        if (party is null)
        {
            return margin;
        }

        RectangleF frame = PartyFrameWidget.Rect(party);
        return margin + Height + HudColumnLayout.Gap > frame.Y && margin < frame.Bottom ? frame.Bottom + HudColumnLayout.Gap : margin;
    }

    /// <summary>Says each result of the server once.</summary>
    public void Step(IWorldReadModel world, ToastFeedWidget toasts)
    {
        PetView pets = world.Pets;
        if (pets.Serial == _seen)
        {
            return;
        }

        _seen = pets.Serial;
        if (PetText.Result(pets.Result) is { } message)
        {
            toasts.Push(message, PetText.IsGood(pets.Result) ? NoticeTone.Success : NoticeTone.Info);
        }
    }

    public static void DrawSkin(SpriteBatch spriteBatch, NineSliceUiSkin skin, PetView pets, float top)
    {
        if (IsShown(pets))
        {
            skin.DrawPanel(spriteBatch, UiPanelStyle.OrnateHighlight, Rect(top), UiPalette.WindowFill, UiPalette.BorderOuter);
        }
    }

    public static void DrawGeometry(GeometryBatch batch, IWorldReadModel world, IVectorArtLibrary? art, float top, float animTime)
    {
        PetView pets = world.Pets;
        if (!IsShown(pets))
        {
            return;
        }

        PetSlotView pet = pets.Slots[pets.ActiveSlot];
        RectangleF r = Rect(top);
        Vector2 portrait = new(r.X + 30f, r.Y + 34f);
        if (art is not null && art.TryGetMonster(pet.Species, out CompiledVectorRig? rig) && rig is not null)
        {
            VectorRigRenderer.DrawPortraitRig(batch, rig, portrait, 40f, Direction8.South, "idle", animTime, palette: CharacterPalette.Default, art: art);
        }

        DrawBar(batch, new RectangleF(r.X + 58f, r.Y + 40f, 128f, 4f), pet.Health / 100f, UiPalette.HpFill);
        DrawBar(batch, new RectangleF(r.X + 58f, r.Y + 48f, 128f, 4f), pet.Fullness / 100f, UiPalette.HungerFill);
        Vector2 origin = world.LocalPlayerInterpolatedPosition;
        if (pets.Hint is { } hint && Vector2.DistanceSquared(hint, origin) > 1f)
        {
            Vector2 direction = Vector2.Normalize(hint - origin);
            Vector2 side = new(-direction.Y, direction.X);
            Vector2 centre = new(r.Right - 20f, r.Y + 36f);
            batch.FillTriangle(
                centre + (direction * 11f),
                centre - (direction * 7f) + (side * 7f),
                centre - (direction * 7f) - (side * 7f),
                pet.Trait == PetTrait.Prospect ? UiPalette.XpFill : UiPalette.DangerBorder);
        }
    }

    public void DrawText(SpriteBatch spriteBatch, BitmapFont font, IWorldReadModel world, float top)
    {
        PetView pets = world.Pets;
        if (!IsShown(pets))
        {
            return;
        }

        PetSlotView pet = pets.Slots[pets.ActiveSlot];
        RectangleF r = Rect(top);
        _title = _label.Format("pets.frame", new TextArg("name", PetText.Name(world, pet.Species)), new TextArg("level", pet.Level));
        NineSliceUiSkin.DrawTruncatedOutlinedString(spriteBatch, font, _title, new Vector2(r.X + 58f, r.Y + 6f), r.Width - 66f, UiPalette.TextPrimary, UiPalette.TextOutline, UiMetrics.CaptionScale);
        string state = pet.KnockedOutUntil is not null
            ? GameText.Get("pets.state.knocked_out")
            : pets.Presence == PetPresence.Hidden
                ? GameText.Get("pets.state.hidden")
                : pet.Fullness == 0 ? GameText.Get("pets.state.hungry") : GameText.Get("pets.state.following");
        NineSliceUiSkin.DrawTruncatedOutlinedString(spriteBatch, font, state, new Vector2(r.X + 58f, r.Y + 22f), r.Width - 90f, UiPalette.TextMuted, UiPalette.TextOutline, UiMetrics.CaptionScale);
    }

    private static void DrawBar(GeometryBatch batch, RectangleF track, float fraction, ColorRgba fill)
    {
        batch.FillRectangle(in track, UiPalette.GaugeTrack);
        RectangleF done = new(track.X, track.Y, MathF.Round(track.Width * Math.Clamp(fraction, 0f, 1f)), track.Height);
        batch.FillRectangle(in done, fill);
    }
}

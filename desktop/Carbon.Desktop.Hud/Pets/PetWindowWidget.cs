// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Globalization;
using System.Numerics;
using Carbon.Contracts.Entities;
using Carbon.Desktop.Abstractions.Hud;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Abstractions.World.Pets;
using Carbon.Desktop.Hud.Rift;
using Carbon.Desktop.Ui.Controls;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Animation;
using Carbon.Desktop.VectorArt.Characters;
using Carbon.Desktop.VectorArt.Rendering;
using Carbon.Graphics.Animation.Directions;
using Carbon.Graphics.Batching;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;

namespace Carbon.Desktop.Hud.Pets;

/// <summary>
/// The pet window (ADR-104, <c>[K]</c>): the stable with level and food, the chosen pet's trait and bars, and the buttons
/// that summon or dismiss it, feed it the item in hand, or release it after a second press.
/// </summary>
internal sealed class PetWindowWidget
{
    private readonly CachedText _titleText = new();
    private (uint Serial, int Slot, uint Held, int Version)? _detail;
    private string _title = string.Empty;
    private readonly string[] _rowLevels = new string[PetWindowLayout.Rows];
    private string _level = string.Empty;
    private string _experience = string.Empty;
    private string _fullness = string.Empty;
    private string _health = string.Empty;
    private string _state = string.Empty;
    private string _feed = string.Empty;
    private int _selected;
    private readonly AskFirst<int> _release = new(LeaveConfirm.MaxSeconds);
    private readonly TimeProvider _time;

    /// <summary>Initializes the window.</summary>
    /// <param name="time">The clock the release question runs on; the system clock by default.</param>
    public PetWindowWidget(TimeProvider? time = null) => _time = time ?? TimeProvider.System;

    /// <summary>Gets whether the next press on release lets the chosen pet go.</summary>
    public bool IsReleaseArmed => _release.IsAsking(this.Now) && _release.WasAskedAbout(_selected);

    private double Now => _time.GetElapsedTime(0).TotalSeconds;

    /// <summary>Selects the chosen pet when the window opens.</summary>
    public void OnOpened(IWorldReadModel world)
    {
        ArgumentNullException.ThrowIfNull(world);
        _selected = Math.Max(0, world.Pets.ActiveSlot);
        _release.Reset();
    }

    /// <summary>Handles a left click; returns whether the window stays open.</summary>
    public bool HandleClick(Vector2 mouse, IWorldReadModel world, IGameplayController controller, int viewportWidth, int viewportHeight)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(controller);
        if (PetWindowLayout.Close(viewportWidth, viewportHeight).Contains(mouse) || !PetWindowLayout.Contains(mouse, viewportWidth, viewportHeight))
        {
            return false;
        }

        PetView pets = world.Pets;
        for (int i = 0; i < pets.Slots.Count; i++)
        {
            if (PetWindowLayout.Row(viewportWidth, viewportHeight, i).Contains(mouse))
            {
                _selected = i;
                _release.Reset();
                return true;
            }
        }

        if (_selected >= pets.Slots.Count)
        {
            return true;
        }

        byte slot = (byte)_selected;
        if (PetWindowLayout.Button(viewportWidth, viewportHeight, 0).Contains(mouse))
        {
            _release.Reset();
            _ = controller.TrySendPetCommand(pets.ActiveSlot == _selected ? PetAction.Dismiss : PetAction.Summon, slot, 0);
        }
        else if (PetWindowLayout.Button(viewportWidth, viewportHeight, 1).Contains(mouse))
        {
            _release.Reset();
            _ = controller.TrySendPetCommand(PetAction.Feed, slot, world.SelectedHotbarSlot);
        }
        else if (PetWindowLayout.Button(viewportWidth, viewportHeight, 2).Contains(mouse) && _release.Press(_selected, this.Now))
        {
            _ = controller.TrySendPetCommand(PetAction.Release, slot, 0);
        }

        return true;
    }

    /// <summary>Draws the window.</summary>
    public void Render(
        SpriteBatch spriteBatch,
        GeometryBatch geometry,
        NineSliceUiSkin skin,
        BitmapFont font,
        in Matrix4x4 projection,
        IWorldReadModel world,
        IVectorArtLibrary? art,
        int viewportWidth,
        int viewportHeight,
        Vector2? mouse,
        float animTime,
        bool pointerDown)
    {
        PetView pets = world.Pets;
        _selected = Math.Clamp(_selected, 0, Math.Max(0, pets.Slots.Count - 1));
        bool any = pets.Slots.Count > 0;
        PetSlotView chosen = any ? pets.Slots[_selected] : default;
        this.Refresh(world, pets, in chosen);

        RectangleF window = PetWindowLayout.Window(viewportWidth, viewportHeight);
        RectangleF close = PetWindowLayout.Close(viewportWidth, viewportHeight);
        RectangleF detail = PetWindowLayout.Detail(viewportWidth, viewportHeight);

        spriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: projection);
        UiWindowFrame.Draw(spriteBatch, skin, in window, UiButton.Resolve(in close, mouse, pointerDown));
        for (int i = 0; i < PetWindowLayout.Rows; i++)
        {
            RectangleF row = PetWindowLayout.Row(viewportWidth, viewportHeight, i);
            bool filled = i < pets.Slots.Count;
            bool hover = filled && mouse is { } point && row.Contains(point);
            UiRow.Draw(spriteBatch, skin, in row, hover || (filled && i == _selected), filled && i == pets.ActiveSlot);
        }

        UiSurface.DrawCard(spriteBatch, skin, detail);
        if (any)
        {
            // The arrow says whose details are on the right; the ember bar says which pet is out.
            RectangleF selected = PetWindowLayout.Row(viewportWidth, viewportHeight, _selected);
            UiPixelGlyphs.Draw(spriteBatch, skin, UiPixelGlyph.ArrowRight, new Vector2(selected.Right - 10f, selected.Y + 34f), UiPalette.TextPrimary);
            for (int i = 0; i < pets.Slots.Count && i < PetWindowLayout.Rows; i++)
            {
                RectangleF row = PetWindowLayout.Row(viewportWidth, viewportHeight, i);
                UiGauge.Draw(spriteBatch, skin, new RectangleF(row.X + 56f, row.Bottom - 9f, row.Width - 66f, UiGauge.Thin), pets.Slots[i].Fullness / 100f, UiPalette.HungerFill);
            }

            float experience = chosen.ExperienceToNext == 0U ? 1f : (float)chosen.Experience / chosen.ExperienceToNext;
            UiGauge.Draw(spriteBatch, skin, Bar(in detail, 0), experience, UiPalette.XpFill);
            UiGauge.Draw(spriteBatch, skin, Bar(in detail, 1), chosen.Fullness / 100f, UiPalette.HungerFill);
            UiGauge.Draw(spriteBatch, skin, Bar(in detail, 2), chosen.Health / 100f, UiPalette.HpFill);
            for (int b = 0; b < 3; b++)
            {
                RectangleF button = PetWindowLayout.Button(viewportWidth, viewportHeight, b);
                UiButton.Draw(spriteBatch, skin, in button, this.Kind(b, pets), UiButton.Resolve(in button, mouse, pointerDown));
            }
        }

        spriteBatch.End();

        geometry.Begin(projection);
        UiWindowFrame.DrawCloseGlyph(geometry, in window);
        for (int i = 0; i < pets.Slots.Count; i++)
        {
            RectangleF row = PetWindowLayout.Row(viewportWidth, viewportHeight, i);
            DrawPortrait(geometry, art, pets.Slots[i].Species, new Vector2(row.X + 28f, row.Y + 31f), 38f, animTime);
        }

        if (any)
        {
            DrawPortrait(geometry, art, chosen.Species, new Vector2(detail.X + 50f, detail.Y + 46f), 80f, animTime);
        }

        geometry.End();

        spriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: projection);
        UiWindowFrame.DrawTitle(spriteBatch, font, _title, window.X + UiMetrics.WindowInset, window.Y, window.Width - 80f);
        this.DrawRows(spriteBatch, font, world, pets, viewportWidth, viewportHeight);
        if (any)
        {
            this.DrawDetail(spriteBatch, font, world, pets, in chosen, in detail, viewportWidth, viewportHeight, mouse, pointerDown);
        }
        else
        {
            DrawWrapped(spriteBatch, font, GameText.Get("pets.empty"), new RectangleF(detail.X + 12f, detail.Y + 12f, detail.Width - 24f, 160f), UiPalette.TextMuted);
        }

        spriteBatch.End();
    }

    private static RectangleF Bar(in RectangleF detail, int index) => new(detail.X + 12f, detail.Y + 154f + (index * 28f), detail.Width - 24f, UiGauge.Thick);

    private static void DrawPortrait(GeometryBatch geometry, IVectorArtLibrary? art, ushort species, Vector2 center, float size, float animTime)
    {
        if (art is null || !art.TryGetMonster(species, out CompiledVectorRig? rig) || rig is null)
        {
            geometry.FillCircle(center, size * 0.3f, UiPalette.TextMuted);
            return;
        }

        VectorRigRenderer.DrawPortraitRig(geometry, rig, center, size, Direction8.South, "idle", animTime, palette: CharacterPalette.Default, art: art);
    }

    private static void Text(SpriteBatch spriteBatch, BitmapFont font, string text, float x, float y, float width, ColorRgba color, float scale = UiMetrics.CaptionScale) =>
        NineSliceUiSkin.DrawTruncatedOutlinedString(spriteBatch, font, text, new Vector2(x, y), width, color, UiPalette.TextOutline, scale);

    // Greedy wrap over spans, so an unchanged paragraph allocates nothing.
    private static void DrawWrapped(SpriteBatch spriteBatch, BitmapFont font, string text, RectangleF box, ColorRgba color)
    {
        ReadOnlySpan<char> rest = text;
        float line = 16f;
        for (float y = box.Y; rest.Length > 0 && y + line <= box.Bottom; y += line)
        {
            int cut = rest.Length;
            while (cut > 0 && font.MeasureString(rest[..cut], TextLayoutOptions.Default, UiMetrics.CaptionScale).Width > box.Width)
            {
                cut = rest[..cut].LastIndexOf(' ');
            }

            cut = cut <= 0 ? rest.Length : cut;
            NineSliceUiSkin.DrawTruncatedOutlinedString(spriteBatch, font, rest[..cut], new Vector2(box.X, y), box.Width, color, UiPalette.TextOutline, UiMetrics.CaptionScale);
            rest = rest[cut..].TrimStart(' ');
        }
    }

    // One ember button at most: summoning a resting pet. Release is red only while it asks.
    private UiButtonKind Kind(int button, PetView pets) => button switch
    {
        0 => pets.ActiveSlot == _selected ? UiButtonKind.Secondary : UiButtonKind.Primary,
        2 => this.IsReleaseArmed ? UiButtonKind.Danger : UiButtonKind.Secondary,
        _ => UiButtonKind.Secondary,
    };

    private void DrawRows(SpriteBatch spriteBatch, BitmapFont font, IWorldReadModel world, PetView pets, int viewportWidth, int viewportHeight)
    {
        for (int i = 0; i < PetWindowLayout.Rows; i++)
        {
            RectangleF row = PetWindowLayout.Row(viewportWidth, viewportHeight, i);
            if (i >= pets.Slots.Count)
            {
                Text(spriteBatch, font, GameText.Get("pets.free_slot"), row.X + 56f, row.Y + 20f, row.Width - 64f, UiPalette.TextMuted);
                continue;
            }

            PetSlotView pet = pets.Slots[i];
            Text(spriteBatch, font, PetText.Name(world, pet.Species), row.X + 56f, row.Y + 8f, row.Width - 108f, UiPalette.TextPrimary);
            float levelWidth = font.MeasureString(_rowLevels[i], TextLayoutOptions.Default, UiMetrics.CaptionScale).Width;
            Text(spriteBatch, font, _rowLevels[i], MathF.Round(row.Right - 10f - levelWidth), row.Y + 8f, 44f, UiPalette.TextWarm);
            string tag = pet.KnockedOutUntil is not null
                ? GameText.Get("pets.state.knocked_out")
                : i == pets.ActiveSlot ? GameText.Get("pets.state.chosen") : PetText.Trait(pet.Trait);
            Text(spriteBatch, font, tag, row.X + 56f, row.Y + 26f, row.Width - 64f, UiPalette.TextMuted);
        }
    }

    private void DrawDetail(
        SpriteBatch spriteBatch,
        BitmapFont font,
        IWorldReadModel world,
        PetView pets,
        in PetSlotView pet,
        in RectangleF detail,
        int viewportWidth,
        int viewportHeight,
        Vector2? mouse,
        bool pointerDown)
    {
        float x = detail.X + 100f;
        float width = detail.Right - x - 10f;
        Text(spriteBatch, font, PetText.Name(world, pet.Species), x, detail.Y + 12f, width, UiPalette.TextPrimary, UiMetrics.BodyScale);
        Text(spriteBatch, font, _level, x, detail.Y + 34f, width, UiPalette.TextWarm);
        Text(spriteBatch, font, _state, x, detail.Y + 52f, width, UiPalette.TextMuted);
        Text(spriteBatch, font, PetText.Trait(pet.Trait), detail.X + 12f, detail.Y + 88f, detail.Width - 24f, UiPalette.TextWarm);
        DrawWrapped(spriteBatch, font, PetText.TraitHint(pet.Trait), new RectangleF(detail.X + 12f, detail.Y + 106f, detail.Width - 24f, 34f), UiPalette.TextMuted);
        Text(spriteBatch, font, _experience, detail.X + 12f, Bar(in detail, 0).Y - 16f, detail.Width - 24f, UiPalette.TextMuted);
        Text(spriteBatch, font, _fullness, detail.X + 12f, Bar(in detail, 1).Y - 16f, detail.Width - 24f, UiPalette.TextMuted);
        Text(spriteBatch, font, _health, detail.X + 12f, Bar(in detail, 2).Y - 16f, detail.Width - 24f, UiPalette.TextMuted);
        for (int b = 0; b < 3; b++)
        {
            RectangleF button = PetWindowLayout.Button(viewportWidth, viewportHeight, b);
            string label = b switch
            {
                0 => GameText.Get(pets.ActiveSlot == _selected ? "pets.button.dismiss" : "pets.button.summon"),
                1 => _feed,
                _ => GameText.Get(this.IsReleaseArmed ? "pets.button.release_confirm" : "pets.button.release"),
            };
            UiButton.DrawLabel(spriteBatch, font, label, in button, UiButton.Resolve(in button, mouse, pointerDown), UiMetrics.CaptionScale);
        }
    }

    private void Refresh(IWorldReadModel world, PetView pets, in PetSlotView chosen)
    {
        int version = GameText.Current.Version;
        _title = _titleText.Format("pets.window_title", new TextArg("count", pets.Slots.Count));

        ItemSlot held = world.Inventory.GetSlot(world.SelectedHotbarSlot);
        (uint, int, uint, int) key = (pets.Serial, _selected, held.ItemId, version);
        if (_detail == key)
        {
            return;
        }

        _detail = key;

        for (int i = 0; i < pets.Slots.Count && i < PetWindowLayout.Rows; i++)
        {
            _rowLevels[i] = GameText.Format("pets.level_short", new TextArg("level", pets.Slots[i].Level));
        }

        _level = GameText.Format("pets.level", new TextArg("level", chosen.Level));
        _experience = chosen.ExperienceToNext == 0U
            ? GameText.Get("pets.experience_top")
            : GameText.Format(
                "pets.experience",
                new TextArg("have", chosen.Experience.ToString(CultureInfo.InvariantCulture)),
                new TextArg("need", chosen.ExperienceToNext.ToString(CultureInfo.InvariantCulture)));
        _fullness = GameText.Format(chosen.Fullness > 0 ? "pets.fullness" : "pets.hungry", new TextArg("value", chosen.Fullness));
        _health = GameText.Format("pets.health", new TextArg("value", chosen.Health));
        _state = chosen.KnockedOutUntil is not null
            ? GameText.Get("pets.state.knocked_out")
            : _selected != pets.ActiveSlot
                ? GameText.Get("pets.state.resting")
                : GameText.Get(pets.Presence == PetPresence.Hidden ? "pets.state.hidden" : "pets.state.following");
        _feed = !held.IsEmpty && world.Items.Rules.ItemCatalog.TryGet(held.ItemId, out ItemCatalogEntry? item) && item is not null
            ? GameText.Format("pets.button.feed_item", new TextArg("item", GameText.ItemName(item.Code, item.Name)))
            : GameText.Get("pets.button.feed");
    }
}

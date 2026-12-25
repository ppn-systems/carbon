// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Hud.Windows;
using Carbon.Desktop.Hud.ItemCells;
using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Ui.Fonts;
using Carbon.Desktop.Hud.Character;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Animation;
using Carbon.Desktop.VectorArt.Characters;
using Carbon.Graphics.Animation.Directions;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Items.Enhancement;
using Carbon.Progression.Skills;
using Carbon.Desktop.VectorArt.Rendering;

namespace Carbon.Desktop.Hud.Inventory;

/// <summary>
/// 42-slot Bag, Armor &amp; Ring modal (<c>[I]</c>) framed in a compact Minecraft-style standalone window: 4 vertical armor
/// slots beside the character preview, 2 top-aligned vertical ring slots, a concise stats &amp; wallet summary card
/// with a Details &amp; Points popup button, rarity borders, clean tooltips, and split/drop dialogs (ADR-020).
/// </summary>
internal sealed class InventoryModalWidget(HudUiState state)
{

    private const float FigureHeight = 128f;
    private const float FigureFootInset = 24f;
    private const float FigureShadowHalfWidth = 30f;
    private const float FigureShadowHalfHeight = 6f;

    private static readonly ColorRgba s_figureShadow = new(18, 22, 40, 170);

    private readonly ItemCardPopup _card = new();
    private readonly InventoryHeroCard _hero = new();
    private readonly InventoryConfirmDialog _dialog = new(state.Marks);
    private readonly CreativeCatalogPanel _creativePanel = new(state);
    private readonly List<SkillDefinition> _skillScratch = new(8);

    /// <summary>Gets the split/confirm dialog state shown on top of the bag.</summary>
    public InventoryDialogState Dialog => _dialog.State;

    /// <summary>Gets the carried slot (<see cref="HudUiState.CarriedInventorySlot"/>), drawn highlighted.</summary>
    public int CarriedSlot => state.CarriedInventorySlot;

    /// <summary>Gets the right-hand Creative Catalog panel (ADR-078).</summary>
    internal CreativeCatalogPanel CreativePanel => _creativePanel;

    private bool ShowCreativeCatalog => state.IsCreativeMode;

    private PlayerModalLayout ComputeCurrentLayout(int viewportWidth, int viewportHeight) =>
        InventoryModalLayout.Compute(viewportWidth, viewportHeight, this.ShowCreativeCatalog);

    public bool ContainsPoint(Vector2 mousePos, int viewportWidth, int viewportHeight)
    {
        PlayerModalLayout layout = this.ComputeCurrentLayout(viewportWidth, viewportHeight);
        return state.IsCreativeMode
            ? CreativeCatalogLayout.ContainsCreativeModal(in layout, mousePos, (int)state.CreativeCatalog.ActiveCategory)
            : PlayerModalTabs.ContainsWindow(in layout, mousePos);
    }

    public bool TryHitTestSlot(Vector2 mousePos, int viewportWidth, int viewportHeight, out ushort slotIndex)
    {
        PlayerModalLayout layout = this.ComputeCurrentLayout(viewportWidth, viewportHeight);
        int limit = state.IsCreativeMode && !state.CreativeCatalog.IsSurvivalTab
            ? PlayerInventoryLayout.HotbarCount
            : PlayerInventoryLayout.TotalCapacity;
        for (int s = 0; s < limit; s++)
        {
            if (InventoryModalLayout.GetSlotRect(in layout, s).Contains(mousePos))
            {
                slotIndex = (ushort)s;
                return true;
            }
        }

        slotIndex = 0;
        return false;
    }

    public bool TryHitTestCharacterDetailsButton(Vector2 mousePos, int viewportWidth, int viewportHeight)
    {
        if (state.IsCreativeMode && !state.CreativeCatalog.IsSurvivalTab)
        {
            return false;
        }

        PlayerModalLayout layout = this.ComputeCurrentLayout(viewportWidth, viewportHeight);
        return InventoryModalLayout.GetCharacterDetailsButtonRect(in layout).Contains(mousePos);
    }

    /// <summary>Gets whether the sort button was hit; the creative catalog pages have none.</summary>
    public bool TryHitTestSortButton(Vector2 mousePos, int viewportWidth, int viewportHeight)
    {
        if (state.IsCreativeMode && !state.CreativeCatalog.IsSurvivalTab)
        {
            return false;
        }

        PlayerModalLayout layout = this.ComputeCurrentLayout(viewportWidth, viewportHeight);
        return InventoryModalLayout.GetSortButtonRect(in layout).Contains(mousePos);
    }

    /// <summary>Gets whether the quick stack button was hit; the creative catalog pages have none.</summary>
    public bool TryHitTestQuickStackButton(Vector2 mousePos, int viewportWidth, int viewportHeight)
    {
        if (state.IsCreativeMode && !state.CreativeCatalog.IsSurvivalTab)
        {
            return false;
        }

        PlayerModalLayout layout = this.ComputeCurrentLayout(viewportWidth, viewportHeight);
        return InventoryModalLayout.GetQuickStackButtonRect(in layout).Contains(mousePos);
    }

    public bool TryHitTestSkillsButton(Vector2 mousePos, int viewportWidth, int viewportHeight)
    {
        if (state.IsCreativeMode && !state.CreativeCatalog.IsSurvivalTab)
        {
            return false;
        }

        PlayerModalLayout layout = this.ComputeCurrentLayout(viewportWidth, viewportHeight);
        return InventoryModalLayout.GetSkillsButtonRect(in layout).Contains(mousePos);
    }

    /// <summary>Gets whether the close button was hit.</summary>
    public bool TryHitTestCloseButton(Vector2 mousePos, int viewportWidth, int viewportHeight)
    {
        PlayerModalLayout layout = this.ComputeCurrentLayout(viewportWidth, viewportHeight);
        return UiWindowFrame.CloseRect(WindowRect(in layout), layout.Scale).Contains(mousePos);
    }

    private static RectangleF WindowRect(in PlayerModalLayout layout) => new(layout.Ox, layout.Oy, layout.PanelW, layout.PanelH);

    public InventoryDialogButton HitTestDialog(Vector2 mousePos, int viewportWidth, int viewportHeight) =>
        _dialog.HitTest(mousePos, viewportWidth, viewportHeight);

    public void DrawSkin(
        SpriteBatch spriteBatch,
        NineSliceUiSkin skin,
        IWorldReadModel world,
        int viewportWidth,
        int viewportHeight,
        Vector2? mouseScreenPos)
    {
        PlayerModalLayout layout = this.ComputeCurrentLayout(viewportWidth, viewportHeight);
        if (world.IsLocalPlayerCreative)
        {
            _creativePanel.DrawInactiveTabsSkin(spriteBatch, skin, in layout, mouseScreenPos);
        }

        RectangleF window = WindowRect(in layout);
        RectangleF close = UiWindowFrame.CloseRect(in window, layout.Scale);
        UiWindowFrame.Draw(spriteBatch, skin, in window, UiButton.Resolve(in close, mouseScreenPos, state.PointerDown), layout.Scale);

        if (world.IsLocalPlayerCreative)
        {
            _creativePanel.DrawSkin(spriteBatch, skin, world, in layout, mouseScreenPos);
        }

        bool showSurvivalBody = !world.IsLocalPlayerCreative || state.CreativeCatalog.IsSurvivalTab;
        if (showSurvivalBody)
        {
            RectangleF dollCard = InventoryModalLayout.GetPaperDollRect(in layout);
            UiSurface.DrawCard(spriteBatch, skin, in dollCard);
            RectangleF heroCard = InventoryModalLayout.GetSummaryCardRect(in layout);
            _hero.Draw(spriteBatch, skin, world, in heroCard);
        }

        InventoryModalLayout.GetBag(in layout).Draw(spriteBatch, skin);

        Span<ItemSlot> slots = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
        world.CopyInventorySlots(slots);
        int slotLimit = showSurvivalBody ? PlayerInventoryLayout.TotalCapacity : PlayerInventoryLayout.HotbarCount;
        for (int s = 0; s < slotLimit && s < slots.Length; s++)
        {
            RectangleF rect = InventoryModalLayout.GetSlotRect(in layout, s);
            ItemCell.Draw(spriteBatch, skin, in rect, this.CellState(world.Items.Rules, in slots[s], s, in rect, mouseScreenPos));
        }

        if (showSurvivalBody)
        {
            RectangleF potentialsBtn = InventoryModalLayout.GetCharacterDetailsButtonRect(in layout);
            this.DrawActionSkin(spriteBatch, skin, in potentialsBtn, highlighted: world.LocalPlayerPotential >= 100UL, enabled: true, mouseScreenPos);

            RectangleF sortBtn = InventoryModalLayout.GetSortButtonRect(in layout);
            this.DrawActionSkin(spriteBatch, skin, in sortBtn, highlighted: false, enabled: true, mouseScreenPos);

            RectangleF stackBtn = InventoryModalLayout.GetQuickStackButtonRect(in layout);
            this.DrawActionSkin(spriteBatch, skin, in stackBtn, highlighted: false, enabled: true, mouseScreenPos);

            RectangleF skillsBtn = InventoryModalLayout.GetSkillsButtonRect(in layout);
            bool hasClassSkills = PlayerModalTabs.HasClassSkills(world, _skillScratch);
            this.DrawActionSkin(spriteBatch, skin, in skillsBtn, highlighted: hasClassSkills && world.LocalTrainingSkillId != 0, enabled: hasClassSkills, mouseScreenPos);
        }
    }

    public int DrawGeometry(
        GeometryBatch batch,
        IWorldReadModel world,
        IVectorArtLibrary? art,
        int viewportWidth,
        int viewportHeight,
        Vector2? mouseScreenPos,
        float animTime,
        GraphicsQuality quality = GraphicsQuality.Medium,
        BitmapFont? searchFont = null)
    {
        PlayerModalLayout layout = this.ComputeCurrentLayout(viewportWidth, viewportHeight);
        float s = layout.Scale;
        Span<ItemSlot> slots = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
        world.CopyInventorySlots(slots);
        bool showSurvivalBody = !world.IsLocalPlayerCreative || state.CreativeCatalog.IsSurvivalTab;

        if (showSurvivalBody)
        {
            RectangleF dollRect = InventoryModalLayout.GetPaperDollRect(in layout);
            if (art is not null && CharacterLookResolver.TryResolve(art, world.Races.Current, world.LocalPlayerLook, out CompiledVectorRig? heroRig, out CharacterPalette palette) && heroRig is not null)
            {
                ItemSlot activeItem = world.SelectedHotbarSlot < slots.Length ? slots[world.SelectedHotbarSlot] : ItemSlot.Empty;
                CompiledItemVectorArt? weaponArt = null;
                if (!activeItem.IsEmpty)
                {
                    _ = art.TryGetItem(activeItem.ItemId, out weaponArt);
                }

                VisualEquipmentLoadout loadout = new(
                    PlayerInventoryLayout.HeadSlot < slots.Length ? (ushort)slots[PlayerInventoryLayout.HeadSlot].ItemId : (ushort)0,
                    PlayerInventoryLayout.ChestSlot < slots.Length ? (ushort)slots[PlayerInventoryLayout.ChestSlot].ItemId : (ushort)0,
                    PlayerInventoryLayout.LegsSlot < slots.Length ? (ushort)slots[PlayerInventoryLayout.LegsSlot].ItemId : (ushort)0,
                    PlayerInventoryLayout.FeetSlot < slots.Length ? (ushort)slots[PlayerInventoryLayout.FeetSlot].ItemId : (ushort)0,
                    (ushort)activeItem.ItemId,
                    ItemEnhancementPolicy.GetUpgradeLevel(in activeItem));

                Vector2 pedPos = new(dollRect.X + MathF.Floor(dollRect.Width * 0.5f), dollRect.Bottom - FigureFootInset);
                DrawFigureShadow(batch, pedPos);
                VectorRigRenderer.DrawEntityRig(
                    batch,
                    heroRig,
                    pedPos,
                    Direction8.South,
                    "idle",
                    animTime,
                    isNormalized: false,
                    targetHeightOverride: FigureHeight,
                    hitFlash: 0f,
                    equippedItem: weaponArt,
                    action: default,
                    swingTimer: 0f,
                    palette: palette,
                    equipment: loadout,
                    art: art);
            }

        }

        RectangleF window = WindowRect(in layout);
        UiWindowFrame.DrawCloseGlyph(batch, in window, s);
        int hoveredSlot = -1;
        int slotLimit = showSurvivalBody ? PlayerInventoryLayout.TotalCapacity : PlayerInventoryLayout.HotbarCount;
        for (int idx = 0; idx < slotLimit && idx < slots.Length; idx++)
        {
            RectangleF rect = InventoryModalLayout.GetSlotRect(in layout, idx);
            if (mouseScreenPos.HasValue && rect.Contains(mouseScreenPos.Value))
            {
                hoveredSlot = idx;
            }

            if (idx >= PlayerInventoryLayout.BagLimit && (slots[idx].IsEmpty || idx == this.CarriedSlot))
            {
                DrawEmptyEquipmentSilhouette(batch, in rect, idx - PlayerInventoryLayout.BagLimit);
            }

            ItemCellState cell = this.CellState(world.Items.Rules, in slots[idx], idx, in rect, mouseScreenPos);
            ItemCell.DrawIcon(batch, art, in rect, in cell, animTime, quality);
        }

        if (world.IsLocalPlayerCreative)
        {
            _ = _creativePanel.DrawGeometry(batch, world, art, in layout, animTime, quality);
        }

        return hoveredSlot;
    }

    public void DrawText(
        SpriteBatch spriteBatch,
        NineSliceUiSkin skin,
        GameFontSet fonts,
        IWorldReadModel world,
        int viewportWidth,
        int viewportHeight,
        Vector2? mouseScreenPos = null)
    {
        BitmapFont uiFont = fonts.Ui;
        BitmapFont numericFont = fonts.Numeric;
        PlayerModalLayout layout = this.ComputeCurrentLayout(viewportWidth, viewportHeight);
        float s = layout.Scale;
        string windowTitle = world.IsLocalPlayerCreative
            ? GameText.Get(CreativeCatalogPanel.CategoryKey(state.CreativeCatalog.ActiveCategory))
            : GameText.Get("hud.window.inventory");
        UiWindowFrame.DrawTitle(spriteBatch, uiFont, windowTitle, layout.ContentX, layout.Oy, layout.ContentW * 0.5f, s);
        if (world.IsLocalPlayerCreative)
        {
            _creativePanel.DrawText(spriteBatch, skin, uiFont, fonts.Caption, in layout, UiPalette.TextOutline);
        }

        ColorRgba black = UiPalette.TextOutline;
        Span<ItemSlot> slots = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
        world.CopyInventorySlots(slots);
        bool showSurvivalBody = !world.IsLocalPlayerCreative || state.CreativeCatalog.IsSurvivalTab;
        if (showSurvivalBody)
        {
            RectangleF heroCard = InventoryModalLayout.GetSummaryCardRect(in layout);
            _hero.DrawText(spriteBatch, skin, fonts, world, in heroCard);
            this.DrawActionsText(spriteBatch, uiFont, world, in layout, mouseScreenPos);
        }

        BagGrid bag = InventoryModalLayout.GetBag(in layout);
        Span<ItemSlot> carriedBag = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
        world.CopyInventorySlots(carriedBag);
        bag.DrawCaption(spriteBatch, uiFont, CountUsed(carriedBag));

        int slotLimit = showSurvivalBody ? PlayerInventoryLayout.TotalCapacity : PlayerInventoryLayout.HotbarCount;
        for (int idx = 0; idx < slotLimit && idx < slots.Length; idx++)
        {
            RectangleF rect = InventoryModalLayout.GetSlotRect(in layout, idx);
            ItemCellState cell = this.CellState(world.Items.Rules, in slots[idx], idx, in rect, mouseScreenPos);
            ItemCell.DrawText(spriteBatch, skin, fonts, in rect, in cell);
        }
    }

    private ItemCellState CellState(ItemRules rules, in ItemSlot item, int index, in RectangleF rect, Vector2? mouse)
    {
        bool carried = index == this.CarriedSlot;
        ItemCellState cell = carried ? ItemCellState.Carried : ItemCellState.Of(rules, in item);
        return cell with
        {
            Hover = mouse is { } point && rect.Contains(point),
            Favorite = !carried && !item.IsEmpty && state.Marks.IsFavorite(item.ItemId),
        };
    }

    private static int CountUsed(ReadOnlySpan<ItemSlot> slots)
    {
        int used = 0;
        for (int i = 0; i < PlayerInventoryLayout.BagLimit && i < slots.Length; i++)
        {
            used += slots[i].IsEmpty ? 0 : 1;
        }

        return used;
    }

    private void DrawActionsText(SpriteBatch spriteBatch, BitmapFont font, IWorldReadModel world, in PlayerModalLayout layout, Vector2? mouse)
    {
        RectangleF potentials = InventoryModalLayout.GetCharacterDetailsButtonRect(in layout);
        this.DrawActionText(spriteBatch, font, in potentials, GameText.Get("inventory.potentials_btn"), enabled: true, mouse);
        RectangleF sort = InventoryModalLayout.GetSortButtonRect(in layout);
        this.DrawActionText(spriteBatch, font, in sort, GameText.Get("inventory.sort"), enabled: true, mouse);
        RectangleF stack = InventoryModalLayout.GetQuickStackButtonRect(in layout);
        this.DrawActionText(spriteBatch, font, in stack, GameText.Get("inventory.quick_stack"), enabled: true, mouse);

        RectangleF skills = InventoryModalLayout.GetSkillsButtonRect(in layout);
        bool hasClassSkills = PlayerModalTabs.HasClassSkills(world, _skillScratch);
        string text = GameText.Get(hasClassSkills && world.LocalTrainingSkillId != 0 ? "inventory.skills_btn_training" : "inventory.skills_btn");
        this.DrawActionText(spriteBatch, font, in skills, text, hasClassSkills, mouse);
    }

    // A flat oval of square cells: no smooth circle under a figure (docs/art/look.md rule 1).
    private static void DrawFigureShadow(GeometryBatch batch, Vector2 feet)
    {
        const float cell = 2f;
        for (float y = -FigureShadowHalfHeight; y < FigureShadowHalfHeight; y += cell)
        {
            float share = (y + (cell * 0.5f)) / FigureShadowHalfHeight;
            float half = MathF.Round(FigureShadowHalfWidth * MathF.Sqrt(1f - (share * share)) / cell) * cell;
            batch.FillRectangle(new RectangleF(feet.X - half, feet.Y + y, half * 2f, cell), s_figureShadow);
        }
    }

    private void DrawActionSkin(
        SpriteBatch spriteBatch,
        NineSliceUiSkin skin,
        in RectangleF rect,
        bool highlighted,
        bool enabled,
        Vector2? mouseScreenPos) =>
        UiButton.Draw(
            spriteBatch,
            skin,
            in rect,
            highlighted ? UiButtonKind.Primary : UiButtonKind.Secondary,
            UiButton.Resolve(in rect, mouseScreenPos, state.PointerDown, enabled));

    private void DrawActionText(SpriteBatch spriteBatch, BitmapFont font, in RectangleF rect, string label, bool enabled, Vector2? mouse)
    {
        UiButtonState button = UiButton.Resolve(in rect, mouse, state.PointerDown, enabled);
        RectangleF at = UiButton.LabelRect(in rect, button);
        NineSliceUiSkin.DrawCenteredText(
            spriteBatch,
            font,
            NineSliceUiSkin.TruncateToWidth(font, label, rect.Width - 8f, UiMetrics.BodyScale),
            in at,
            UiButton.TextColor(button),
            UiPalette.TextOutline,
            UiMetrics.BodyScale);
    }

    public void DrawTopOverlayGeometry(
        GeometryBatch batch,
        GameFontSet fonts,
        IWorldReadModel world,
        IVectorArtLibrary? art,
        int viewportWidth,
        int viewportHeight,
        Vector2? mouseScreenPos,
        bool softShadows,
        float time = 0f,
        GraphicsQuality quality = GraphicsQuality.High)
    {
        PlayerModalLayout layout = this.ComputeCurrentLayout(viewportWidth, viewportHeight);
        Span<ItemSlot> slots = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
        world.CopyInventorySlots(slots);

        if (this.Dialog.IsOpen)
        {
            _dialog.DrawGeometry(batch, world, art, in layout, mouseScreenPos, state.PointerDown, softShadows);
            return;
        }

        if (this.CarriedSlot >= 0 && mouseScreenPos is { } pointer)
        {
            if (this.CarriedSlot < slots.Length)
            {
                ItemCellState carried = ItemCellState.Of(world.Items.Rules, in slots[this.CarriedSlot]);
                DragGhost.DrawIcon(batch, art, in carried, pointer, time, quality);
            }

            return;
        }

        if (world.IsLocalPlayerCreative)
        {
            _creativePanel.DrawCarriedIcon(batch, art, world, mouseScreenPos, time, quality);
        }
    }

    public void DrawTopOverlayText(
        SpriteBatch spriteBatch,
        GameFontSet fonts,
        IWorldReadModel world,
        int viewportWidth,
        int viewportHeight,
        Vector2? mouseScreenPos)
    {
        PlayerModalLayout layout = this.ComputeCurrentLayout(viewportWidth, viewportHeight);
        Span<ItemSlot> slots = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
        world.CopyInventorySlots(slots);

        if (this.Dialog.IsOpen)
        {
            _dialog.DrawText(spriteBatch, fonts.Ui, world, in layout, mouseScreenPos, state.PointerDown);
            return;
        }

        if (mouseScreenPos is not { } pointer)
        {
            return;
        }

        if (this.CarriedSlot >= 0)
        {
            if (this.CarriedSlot < slots.Length)
            {
                DragGhost.DrawText(spriteBatch, fonts.Numeric, slots[this.CarriedSlot].Quantity, pointer);
            }

            return;
        }

        if (world.IsLocalPlayerCreative)
        {
            _creativePanel.DrawCarriedText(spriteBatch, fonts, pointer);
        }
    }

    /// <summary>Draws the card of the hovered cell on top of the window, unless a stack is carried or a dialog is open.</summary>
    internal void DrawCard(in HudWindowFrame frame, int hoveredSlot)
    {
        bool carrying = this.CarriedSlot >= 0 || (frame.World.IsLocalPlayerCreative && state.CreativeCatalog.CarriedItemId != 0);
        if (this.Dialog.IsOpen || carrying)
        {
            _card.Hide();
            _creativePanel.HideCard();
            return;
        }

        PlayerModalLayout layout = this.ComputeCurrentLayout(frame.ViewportWidth, frame.ViewportHeight);
        Span<ItemSlot> slots = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
        frame.World.CopyInventorySlots(slots);
        if (hoveredSlot >= 0 && hoveredSlot < slots.Length && !slots[hoveredSlot].IsEmpty)
        {
            RectangleF anchor = InventoryModalLayout.GetSlotRect(in layout, hoveredSlot);
            _card.Render(
                in frame, in slots[hoveredSlot], in anchor, hoveredSlot,
                actions: ItemCardActions.QuickMove | ItemCardActions.Split | ItemCardActions.Favorite,
                favorite: state.Marks.IsFavorite(slots[hoveredSlot].ItemId));
            _creativePanel.HideCard();
            return;
        }

        _card.Hide();
        if (frame.World.IsLocalPlayerCreative)
        {
            _creativePanel.DrawCard(in frame, in layout);
        }
    }

    internal static RectangleF GetCharacterDetailsButtonRectForTesting(in PlayerModalLayout layout) =>
        InventoryModalLayout.GetCharacterDetailsButtonRect(in layout);

    internal static RectangleF GetSkillsButtonRectForTesting(in PlayerModalLayout layout) =>
        InventoryModalLayout.GetSkillsButtonRect(in layout);

    internal static RectangleF GetDialogButtonRectForTesting(in PlayerModalLayout layout, InventoryDialogButton button) =>
        InventoryConfirmDialog.GetButtonRect(in layout, button);

    internal static RectangleF GetSlotRectForTesting(in PlayerModalLayout layout, int slotIndex) =>
        InventoryModalLayout.GetSlotRect(in layout, slotIndex);

    private static void DrawEmptyEquipmentSilhouette(GeometryBatch batch, in RectangleF rect, int armorIndex)
    {
        float cx = rect.X + (rect.Width * 0.5f);
        float cy = rect.Y + (rect.Height * 0.5f);
        float u = rect.Width / 46f;
        ColorRgba ghost = UiPalette.SocketSilhouette;

        if (armorIndex is < 0 or >= 4)
        {
            batch.DrawCircle(new Vector2(cx, cy + (1f * u)), 8f * u, ghost, 16, MathF.Max(2f, 3f * u));
            batch.FillCircle(new Vector2(cx, cy - (9f * u)), 3f * u, ghost, 8);
            return;
        }

        switch (armorIndex)
        {
            case 0: // Helmet
                batch.FillRectangle(new RectangleF(cx - (10f * u), cy - (9f * u), 20f * u, 12f * u), ghost);
                batch.FillRectangle(new RectangleF(cx - (12f * u), cy + (1f * u), 24f * u, 5f * u), ghost);
                break;
            case 1: // Chestplate
                batch.FillRectangle(new RectangleF(cx - (13f * u), cy - (10f * u), 26f * u, 7f * u), ghost);
                batch.FillRectangle(new RectangleF(cx - (9f * u), cy - (3f * u), 18f * u, 14f * u), ghost);
                break;
            case 2: // Greaves / Legs
                batch.FillRectangle(new RectangleF(cx - (9f * u), cy - (11f * u), 18f * u, 6f * u), ghost);
                batch.FillRectangle(new RectangleF(cx - (9f * u), cy - (5f * u), 7f * u, 16f * u), ghost);
                batch.FillRectangle(new RectangleF(cx + (2f * u), cy - (5f * u), 7f * u, 16f * u), ghost);
                break;
            default: // Boots
                batch.FillRectangle(new RectangleF(cx - (10f * u), cy - (8f * u), 7f * u, 12f * u), ghost);
                batch.FillRectangle(new RectangleF(cx - (12f * u), cy + (3f * u), 10f * u, 6f * u), ghost);
                batch.FillRectangle(new RectangleF(cx + (3f * u), cy - (8f * u), 7f * u, 12f * u), ghost);
                batch.FillRectangle(new RectangleF(cx + (2f * u), cy + (3f * u), 10f * u, 6f * u), ghost);
                break;
        }
    }
}

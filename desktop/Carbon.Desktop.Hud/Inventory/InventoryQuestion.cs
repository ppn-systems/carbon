// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.Abstractions.Configuration.Profiles;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Localization.Text;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Desktop.Hud.ItemCells;
using Carbon.Desktop.Rendering.World.Actors.Badges;
using Carbon.Desktop.Ui.Controls;
using Carbon.Desktop.Ui.Controls.Layout;
using Carbon.Desktop.Ui.Skin.Elements;
using Carbon.Graphics.Batching;
using Carbon.Graphics.Batching.Common;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;

namespace Carbon.Desktop.Hud.Inventory;

/// <summary>
/// The question the inventory asks before it splits, drops, destroys or clears (ADR-020): it says what a
/// <see cref="UiConfirmDialog"/> shows for the open <see cref="InventoryDialogState"/> and draws the item's cell and the
/// amount. The strings are rebuilt only when the question, its amount or the language changes.
/// </summary>
internal sealed class InventoryQuestion
{
    private readonly CharacterMarks _marks;
    private readonly IWorldInventoryView _inventory;
    private readonly UiConfirmDialog _dialog = new();
    private readonly CachedText _amount = new();
    private (InventoryDialogKind Kind, ItemSlot Item, int Quantity, bool Favorite, int Version) _key = (InventoryDialogKind.None, ItemSlot.Empty, -1, false, -1);
    private UiDialogContent _content;
    private ItemSlot _item;
    private int _quantity;

    internal InventoryQuestion(CharacterMarks marks, IWorldInventoryView inventory)
    {
        _marks = marks;
        _inventory = inventory;
    }

    /// <summary>Gets the dialog state (kind, item, quantity).</summary>
    public InventoryDialogState State { get; } = new();

    /// <summary>Gets whether anything of the dialog is on screen, also while it leaves.</summary>
    public bool IsVisible => this.State.IsOpen || _dialog.IsVisible;

    /// <summary>Dropping or destroying is destructive; splitting a stack is not.</summary>
    internal static UiButtonKind ConfirmKind(InventoryDialogKind kind) =>
        kind is InventoryDialogKind.ConfirmDrop or InventoryDialogKind.ConfirmDestroy or InventoryDialogKind.ConfirmClearBag ? UiButtonKind.Danger : UiButtonKind.Primary;

    public InventoryDialogButton HitTest(Vector2 mouse, int viewportWidth, int viewportHeight) =>
        !this.State.IsOpen ? InventoryDialogButton.None : this.LayoutFor(viewportWidth, viewportHeight).HitTest(mouse) switch
        {
            UiDialogPart.Confirm => InventoryDialogButton.Confirm,
            UiDialogPart.Cancel => InventoryDialogButton.Cancel,
            UiDialogPart.Minus => InventoryDialogButton.Minus,
            UiDialogPart.Plus => InventoryDialogButton.Plus,
            UiDialogPart.Body => InventoryDialogButton.Body,
            UiDialogPart.Max or UiDialogPart.Outside or _ => InventoryDialogButton.None,
        };

    /// <summary>Gets where <paramref name="button"/> is, for hit tests and keyboard focus.</summary>
    public RectangleF ButtonRect(InventoryDialogButton button, int viewportWidth, int viewportHeight)
    {
        UiDialogLayout layout = this.LayoutFor(viewportWidth, viewportHeight);
        return button switch
        {
            InventoryDialogButton.Confirm => layout.Confirm,
            InventoryDialogButton.Cancel => layout.Cancel,
            InventoryDialogButton.Minus => layout.HasStepper ? layout.Minus : RectangleF.Empty,
            InventoryDialogButton.Plus => layout.HasStepper ? layout.Plus : RectangleF.Empty,
            InventoryDialogButton.None or InventoryDialogButton.Body or _ => RectangleF.Empty,
        };
    }

    /// <summary>Draws the dialog over the window in its own passes; it keeps what it asked while it leaves.</summary>
    public void Render(in HudWindowFrame frame, bool pointerDown)
    {
        if (this.State.IsOpen)
        {
            this.Describe(_inventory);
        }

        _dialog.Update(this.State.IsOpen, in _content, frame.AnimTime, frame.ReduceMotion);
        if (!_dialog.IsVisible)
        {
            return;
        }

        int width = frame.ViewportWidth;
        int height = frame.ViewportHeight;
        UiDialogLayout layout = _dialog.Layout(width, height);
        RectangleF cell = layout.Cell;
        RectangleF stepper = layout.Stepper;
        ItemCellState state = ItemCellState.Of(_inventory.Items.Rules, in _item);

        frame.SpriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: frame.ScreenProj);
        _dialog.Draw(frame.SpriteBatch, frame.Skin, width, height, frame.Mouse, pointerDown);
        ItemCell.Draw(frame.SpriteBatch, frame.Skin, in cell, in state);
        if (layout.HasStepper)
        {
            UiStepper.Draw(
                frame.SpriteBatch, frame.Skin, in stepper, _quantity, 1, _item.Quantity - 1, hasMax: false, frame.Mouse, pointerDown, _dialog.Alpha);
        }

        frame.SpriteBatch.End();

        frame.Geometry.Begin(frame.ScreenProj);
        ItemCell.DrawIcon(frame.Geometry, frame.Art, in cell, in state, frame.AnimTime, frame.Quality);
        frame.Geometry.End();

        frame.SpriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: frame.ScreenProj);
        _dialog.DrawText(frame.SpriteBatch, frame.Fonts.Ui, width, height, frame.Mouse, pointerDown);
        ItemCell.DrawText(frame.SpriteBatch, frame.Skin, frame.Fonts, in cell, in state);
        if (layout.HasStepper)
        {
            string amount = _amount.Format("inventory.split.body", new TextArg("count", _quantity), new TextArg("total", _item.Quantity));
            UiStepper.DrawText(frame.SpriteBatch, frame.Fonts.Ui, in stepper, amount, default, _dialog.Alpha);
        }

        frame.SpriteBatch.End();
    }

    private UiDialogLayout LayoutFor(int viewportWidth, int viewportHeight) =>
        UiDialogLayout.For(viewportWidth, viewportHeight, hasCell: true, hasStepper: this.State.Kind == InventoryDialogKind.Split);

    private void Describe(IWorldInventoryView inventory)
    {
        InventoryDialogState d = this.State;
        _item = d.Item;
        _quantity = d.Quantity;
        int version = GameText.Current.Version;
        bool favorite = _marks.IsFavorite(d.Item.ItemId);
        if (_key == (d.Kind, d.Item, d.Quantity, favorite, version))
        {
            return;
        }

        ItemSlot item = d.Item;
        byte upg = item.UpgradeLevel;
        string name = inventory.Items.Rules.ItemCatalog.TryGet(item.ItemId, out ItemCatalogEntry? entry)
            ? GameText.ItemName(entry.Code, inventory.Items.GetDisplayName(item.ItemId))
            : inventory.Items.GetDisplayName(item.ItemId);
        if (upg > 0)
        {
            name = GameText.Format("inventory.enhanced_name", new TextArg("name", name), new TextArg("level", upg));
        }

        int qty = d.EffectiveQuantity;
        (string title, string text, string confirm) = d.Kind switch
        {
            InventoryDialogKind.Split => (
                GameText.Get("inventory.split.title"),
                GameText.Get("inventory.split.hint"),
                GameText.Get("inventory.split.confirm")),
            InventoryDialogKind.ConfirmDestroy => (
                GameText.Get("inventory.destroy.title"),
                GameText.Get("inventory.destroy.body_favorite"),
                GameText.Get("inventory.destroy.confirm")),
            InventoryDialogKind.ConfirmClearBag => (
                GameText.Get("inventory.clear_bag.title"),
                GameText.Get("inventory.clear_bag.body_favorite"),
                GameText.Get("inventory.clear_bag.confirm")),
            InventoryDialogKind.ConfirmDrop or InventoryDialogKind.None or _ => (
                GameText.Get("inventory.drop.title"),
                GameText.Plural(favorite ? "inventory.drop.favorite_body" : "inventory.drop.body", qty, new TextArg("count", qty)),
                GameText.Get("inventory.drop.confirm")),
        };
        ItemRarity rarity = ItemRarities.Of(inventory.Items.Rules, item.ItemId);
        _content = new UiDialogContent(
            title, name, ItemRarityColors.GetTitle(rarity), text, confirm, GameText.Get("inventory.cancel"), ConfirmKind(d.Kind),
            HasCell: true, HasStepper: d.Kind == InventoryDialogKind.Split);
        _key = (d.Kind, d.Item, d.Quantity, favorite, version);
    }
}

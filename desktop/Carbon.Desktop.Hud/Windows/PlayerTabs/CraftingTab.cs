// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Configuration.Settings;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Hud.Common;
using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Desktop.Hud.Crafting;
using Carbon.Desktop.Hud.Economy.Stations;
using Carbon.Desktop.Hud.Elements;
using Carbon.Desktop.Hud.ItemCells.Stage;
using Carbon.Desktop.Ui.Controls.Text;
using Carbon.Economy.Vendor;
using Carbon.Graphics.Batching;
using Carbon.Graphics.Batching.Common;
using Carbon.Items.Crafting;

namespace Carbon.Desktop.Hud.Windows.PlayerTabs;

/// <summary>The player window's Crafting tab.</summary>
public sealed class CraftingTab : HudPlayerTab
{
    // A frame further from the last one than this is the window opening again.
    private const float ReopenedAfter = 0.25f;

    private readonly HudSurface _surface;
    private readonly CraftingModalWidget _widget;
    private readonly StationSwitch _switch;
    private readonly IWorldInventoryView _inventory;
    private readonly IWorldEconomyView _economy;
    private readonly IBagRequests _bag;
    private float _lastDrawn = float.NegativeInfinity;

    internal CraftingTab(
        HudSurface surface,
        StationSwitch stations,
        IWorldInventoryView inventory,
        IWorldEconomyView economy,
        IWorldTerrainView terrain,
        INpcCapabilityLookup npcs,
        IBagRequests bag)
    {
        _inventory = inventory;
        _economy = economy;
        _bag = bag;
        _switch = stations;
        _surface = surface;
        _widget = new CraftingModalWidget(inventory, economy, terrain, npcs, this.Search, surface.State.Marks);
    }

    /// <summary>Raised with the recipe the tab has asked the server to craft; no answer says when it is done.</summary>
    public event Action<ushort>? Asked;

    /// <summary>Gets the recipe search box.</summary>
    public TextFieldBuffer Search { get; } = new(maxLength: 32);

    /// <summary>Lists only what <paramref name="station"/> makes, or everything for <see langword="null"/>.</summary>
    internal void ShowStation(CraftingStation? station) => _widget.Browser.ShowStation(station);

    /// <summary>Gets the station whose recipes alone are listed, if any.</summary>
    internal CraftingStation? Station => _widget.Browser.Station;

    /// <summary>Gets the item the shown recipe makes, or 0.</summary>
    internal uint ChosenItem() =>
        _widget.Browser.TryGetChosen(_inventory.Items.Rules, out CraftingRecipe? chosen) ? chosen.Output.ItemId : 0U;

    /// <summary>Shows the recipe that makes <paramref name="itemId"/>, if the window has one.</summary>
    internal void ShowRecipeOf(uint itemId) => _widget.Browser.SelectRecipeOf(itemId);

    internal override PlayerModalTab Tab => PlayerModalTab.Crafting;

    internal override bool IsCapturingText => this.IsShowing && this.Search.IsFocused;

    internal override void Render(in HudWindowFrame f)
    {
        if (f.AnimTime - _lastDrawn > ReopenedAfter)
        {
            _widget.Open();
        }

        _lastDrawn = f.AnimTime;
        _widget.Browser.LeaveStationOutOfReach();
        bool pointerDown = _surface.State.PointerDown;
        StationOffer offer = StationScreens.Read(_economy, StationScreen.Craft);
        RectangleF window = Frame(f.ViewportWidth, f.ViewportHeight);
        f.SpriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: f.ScreenProj);
        _widget.DrawSkin(f.SpriteBatch, f.Skin, f.ViewportWidth, f.ViewportHeight, f.Mouse, pointerDown, f.AnimTime, f.ReduceMotion);
        StationSwitch.DrawSkin(f.SpriteBatch, f.Skin, in window, in offer, StationScreen.Craft, f.Mouse, pointerDown);
        f.SpriteBatch.End();

        DisplaySettings display = _surface.Settings.Display;
        ThingStageStyle style = ThingStageStyle.Of(in f, display, _surface.QualityInUse);
        f.Geometry.Begin(f.ScreenProj);
        _widget.DrawGeometry(f.Geometry, f.Art, f.ViewportWidth, f.ViewportHeight, f.AnimTime, style);
        StationSwitch.DrawGlyphs(f.Geometry, in window, in offer, StationScreen.Craft);
        f.Geometry.End();

        f.SpriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: f.ScreenProj);
        _widget.DrawText(
            f.SpriteBatch, f.Skin, f.Fonts, f.ViewportWidth, f.ViewportHeight, f.Mouse, pointerDown, StationSwitchLayout.Left(in window, in offer));
        f.SpriteBatch.End();

        _widget.DrawCard(in f);
        _switch.DrawTip(in f, in window, in offer);
    }

    internal override bool HitCloseButton(Vector2 mouse, int width, int height) => CraftingModalWidget.TryHitTestCloseButton(mouse, width, height);

    internal override bool Contains(Vector2 mouse, int width, int height) => _widget.ContainsPoint(mouse, width, height);

    internal override TextFieldBuffer? TextField => this.Search;

    internal override bool HandleWheel(IWorldSession session, in HudWindowInput p, int notches)
    {
        _widget.Scroll(notches);
        return true;
    }

    internal override void HandleDrag(IWorldSession session, in HudWindowInput p) => _widget.Drag(p.Mouse, p.ViewportWidth, p.ViewportHeight);

    internal override void HandleConfirm(IWorldSession session, in HudWindowInput p) => this.Search.IsFocused = false;

    internal override bool HandlePointer(IWorldSession session, in HudWindowInput p)
    {
        if (p.Button != HudMouseButton.Left)
        {
            return false;
        }

        if (_switch.TryPress(p.Mouse, Frame(p.ViewportWidth, p.ViewportHeight), StationScreen.Craft, _economy))
        {
            return true;
        }

        if (!this.Contains(p.Mouse, p.ViewportWidth, p.ViewportHeight) ||
            CraftingModalWidget.TryHitTestCloseButton(p.Mouse, p.ViewportWidth, p.ViewportHeight))
        {
            this.Window!.Registry.Close(this.Window);
        }
        else if (_widget.TryHandleClick(p.Mouse, p.ViewportWidth, p.ViewportHeight, out ushort recipe, out ushort quantity, p.Shift) &&
                 recipe != 0 && quantity != 0 && _bag.TryCraftRecipe(recipe, quantity))
        {
            this.Asked?.Invoke(recipe);
        }

        return true;
    }

    internal override void CollectFocus(HudFocusTargets targets, IWorldSession world, int width, int height)
    {
        _widget.CollectFocus(targets, width, height);
        RectangleF window = Frame(width, height);
        StationSwitch.CollectFocus(targets, in window, StationScreens.Read(_economy, StationScreen.Craft));
    }

    private static RectangleF Frame(int width, int height)
    {
        PlayerModalLayout layout = PlayerModalTabs.ComputeCraftingLayout(width, height);
        return PlayerModalTabs.WindowRect(in layout);
    }
}

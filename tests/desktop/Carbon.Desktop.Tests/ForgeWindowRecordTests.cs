// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using System.Text;
using Carbon.App.Abstractions.Catalogs;
using Carbon.App.Abstractions.Configuration.Profiles;
using Carbon.App.Hud.Crafting.Gems;
using Carbon.App.Hud.Common;
using Carbon.App.Hud.Common.Frames;
using Carbon.App.Hud.Composition;
using Carbon.App.Hud.Crafting.Forge;
using Carbon.App.Hud.Economy.Stations;
using Carbon.App.Hud.Elements;
using Carbon.App.Hud.Windows.Stations;
using Carbon.App.Ui.Fonts;
using Carbon.App.VectorArt;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.OpenGL.Abstractions;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Enchanting;
using Carbon.Items.Enhancement;
using FluentAssertions;
using NSubstitute;
using Xunit;
using static Carbon.Desktop.Tests.ForgeWindowPlaces;

namespace Carbon.Desktop.Tests;

/// <summary>
/// What a click, the wheel and the keyboard do in the forge window: the requests sent with their values, the chosen piece
/// and the controls the keyboard walks (prompt 324). Only the places in <see cref="ForgeWindowPlaces"/> move with a layout.
/// </summary>
public sealed class ForgeWindowRecordTests : IDisposable
{
    private readonly SubstituteWorldSession _world = new();
    private readonly SyncedItemCatalog _items = new();
    private readonly HudState _state = new();
    private readonly UiScaleState _ui = new(() => null);
    private readonly HudOverlay _hud;
    private readonly StringBuilder _transcript = new();

    public ForgeWindowRecordTests()
    {
        _world.Inner.Items.Returns(_items);
        _world.Inner.LocalPlayerGold.Returns(1_000_000L);
        _world.Inner.IsNearForgeStation(Arg.Any<float>()).Returns(true);
        _hud = new HudOverlay(_world, Substitute.For<IGraphicsDevice>(), new HudStores(string.Empty, TestMachine.Resources, PlayerFiles.InMemory()), Substitute.For<IVectorArtLibrary>(), _state, _ui);
        _hud.State.Windows.Open(_hud.ForgeWindow);
    }

    private ForgeWindow Window => _hud.ForgeWindow;

    public void Dispose()
    {
        _hud.Dispose();
        _ui.Dispose();
        ((IAsyncDisposable)_world).DisposeAsync().AsTask().GetAwaiter().GetResult();
    }

    [Fact]
    public void TheEnhanceTab_SendsAndChoosesWhatWasRecorded()
    {
        EnhancementTable table = _items.Rules.Enhancement;
        ItemSlot sword = new(StarterGameCatalog.IronSword, 1, UpgradeLevel: table.DestroyMinLevel);
        ItemEnhancementRules.TryGetStep(_items.Rules, in sword, out EnhancementStep? step).Should().BeTrue();
        this.Stock(step!);
        _world.Inventory[0] = sword;
        _world.Inventory[1] = sword with { UpgradeLevel = (byte)(sword.UpgradeLevel - 1) };
        _world.Inventory[PlayerInventoryLayout.BagLimit] = sword with { UpgradeLevel = 2 };
        int scroll = 0;
        while (!table.Protections[scroll].AppliesTo(step!))
        {
            scroll++;
        }

        _world.Inventory[10] = new ItemSlot(table.Protections[scroll].ItemId, 2);

        this.Note("open");
        this.Press(Piece(1), "risky sword");
        this.Press(EnhanceButton, "action");
        this.Press(Protection(scroll, table.Protections.Length), "scroll chip");
        this.Press(EnhanceButton, "action");
        this.Press(Protection(-1, table.Protections.Length), "no scroll chip");
        this.Press(Piece(2), "third piece");
        this.Press(EnhanceButton, "action");
        this.Keys("keys");
        _world.Inner.Forge.TryUpgrade(Arg.Any<ushort>(), Arg.Any<ushort>(), Arg.Any<byte>()).Returns(true);
        this.Press(EnhanceButton, "action");
        this.Press(EnhanceButton, "action during the work");
        this.Press(Close, "close");

        _transcript.ToString().ReplaceLineEndings("\n").Should().Be(Enhance);
    }

    [Fact]
    public void TheEnchantTab_SendsAndChoosesWhatWasRecorded()
    {
        ItemEnchantments two = new(0x0102_0101UL, 2);
        _world.Inventory[0] = new ItemSlot(StarterGameCatalog.IronSword, 1, Enchantments: two);
        _world.Inventory[10] = new ItemSlot(_items.Rules.Enchantments.Scrolls.GetScrollItemId(ScrollGrade.Minor), 1);
        _world.Inventory[11] = new ItemSlot(_items.Rules.Enchantments.Scrolls.CleansingScrollId, 1);

        this.Press(Tab(1), "enchant tab");
        this.Press(ActionButton, "action");
        this.Press(Choice(3), "cleanse scroll");
        this.Press(ActionButton, "action without a line");
        this.Press(Line(1), "second line");
        this.Press(ActionButton, "action");
        this.Keys("keys");
        this.Press(Choice(4), "reroll scroll, not carried");
        this.Press(ActionButton, "action");

        _transcript.ToString().ReplaceLineEndings("\n").Should().Be(Enchant);
    }

    [Fact]
    public void TheGemTab_SendsAndChoosesWhatWasRecorded()
    {
        uint piece = 1;
        while (_items.Rules.Gems.GetSocketCount(piece) < 2)
        {
            piece++;
        }

        Gem ruby = Gem.Of(GemKind.Ruby, 1);
        _world.Inventory[0] = new ItemSlot(piece, 1, Sockets: default(ItemSockets).DrillNext().DrillNext().With(1, Gem.Of(GemKind.Topaz, 2)));
        _world.Inventory[1] = new ItemSlot(_items.Rules.Gems.ItemOf(ruby), 3);
        _world.Inventory[2] = new ItemSlot(_items.Rules.Gems.RoughGemItemId, 1);

        this.Press(Tab(2), "gem tab");
        this.Press(ActionButton, "insert without a gem");
        this.Press(Kind(0), "ruby");
        this.Press(ActionButton, "insert");
        this.Press(Socket(1), "set socket");
        this.Press(ActionButton, "remove");
        this.Keys("keys");

        _transcript.ToString().ReplaceLineEndings("\n").Should().Be(Gems);
    }

    [Fact]
    public void TheCombineTab_SendsAndChoosesWhatWasRecorded()
    {
        _world.Inventory[1] = new ItemSlot(_items.Rules.Gems.ItemOf(Gem.Of(GemKind.Ruby, 1)), 9);
        _world.Inventory[2] = new ItemSlot(_items.Rules.Gems.RoughGemItemId, 1);

        this.Press(Tab(3), "combine tab");
        this.Press(One, "combine one");
        this.Press(All, "combine all");
        this.Press(Cut, "cut");
        this.Keys("keys");
        _world.Inventory[3] = new ItemSlot(_items.Rules.Gems.ItemOf(Gem.Of(GemKind.Sapphire, 2)), 1);
        this.Press(Kind3(1), "sapphire");
        this.Press(One, "combine without enough gems");
        this.Press(All, "combine all without enough gems");
        this.Keys("keys");
        this.Press(Kind3(0), "ruby");
        _world.Inner.LocalPlayerGold.Returns(0L);
        this.Press(Ring(0), "level I with no gold");
        this.Press(One, "combine with no gold");
        this.Press(All, "combine all with no gold");
        this.Keys("keys");

        _transcript.ToString().ReplaceLineEndings("\n").Should().Be(Combine);
    }

    [Fact]
    public void TheWheelAndADrag_MoveTheList()
    {
        for (int i = 0; i < 40; i++)
        {
            _world.Inventory[i] = new ItemSlot(StarterGameCatalog.IronSword, 1, UpgradeLevel: (byte)(i % 9));
        }

        this.Note("open");
        this.Press(Piece(0), "first piece");
        this.Wheel(2);
        this.Press(Piece(0), "first piece");
        this.Wheel(-1);
        this.Press(Piece(0), "first piece");

        _transcript.ToString().ReplaceLineEndings("\n").Should().Be(Wheels);
    }

    private void Stock(EnhancementStep step)
    {
        int slot = 20;
        foreach (Carbon.Items.Crafting.RecipeIngredient material in step.MaterialSpan)
        {
            _world.Inventory[slot++] = new ItemSlot(material.ItemId, material.Quantity * 4);
        }
    }

    private void Press(RectangleF rect, string name)
    {
        Vector2 point = new(rect.X + (rect.Width * 0.5f), rect.Y + (rect.Height * 0.5f));
        WindowInput input = new(point, Width, Height, LeftPressed: true);
        _ = this.Window.HandlePointer(in input);
        this.Note(name);
    }

    private void Wheel(int notches)
    {
        WindowInput input = new(default, Width, Height, Wheel: notches);
        _ = this.Window.HandleWheel(in input, notches);
        this.Note($"wheel {notches}");
    }

    private void Note(string what)
    {
        _ = _transcript.Append(what).Append(": ");
        foreach (NSubstitute.Core.ICall call in _world.Inner.Forge.ReceivedCalls())
        {
            string name = call.GetMethodInfo().Name;
            if (name.StartsWith("Try", StringComparison.Ordinal))
            {
                _ = _transcript.Append(name).Append('(').AppendJoin(',', call.GetArguments()).Append(") ");
            }
        }

        _world.Inner.Forge.ClearReceivedCalls();
        _ = _transcript.Append(_state.Windows.Current is ForgeWindow ? $"slot {this.Window.ResolveTargetSlot()}" : "closed").Append('\n');
    }

    private void Keys(string what)
    {
        FocusTargets targets = new();
        this.Window.CollectFocus(targets, Width, Height);
        Dictionary<RectangleF, string> names = this.Names();
        _ = _transcript.Append(what).Append(':');
        for (int i = 0; i < targets.Count; i++)
        {
            _ = _transcript.Append(' ').Append(names.TryGetValue(targets[i], out string? name) ? name : "?");
        }

        _ = _transcript.Append('\n');
    }

    private static RectangleF EnhanceButton
    {
        get
        {
            (float ox, float oy) = ForgeAnvilLayout.ComputeOrigin(Width, Height);
            return ForgeAnvilLayout.GetSeriesButtonRect(ox, oy);
        }
    }

    private static RectangleF Attempts(int index)
    {
        (float ox, float oy) = ForgeAnvilLayout.ComputeOrigin(Width, Height);
        return ForgeAnvilLayout.GetAttemptRect(ox, oy, index);
    }

    private Dictionary<RectangleF, string> Names()
    {
        Dictionary<RectangleF, string> names = [];
        for (int i = 0; i < ForgeAnvilLayout.TabCount; i++)
        {
            names[Tab(i)] = $"tab{i}";
        }

        for (int i = 0; i < 8; i++)
        {
            names[Piece(i)] = $"piece{i}";
        }

        int protections = _items.Rules.Enhancement.Protections.Length;
        for (int i = -1; i < protections; i++)
        {
            names[Protection(i, protections)] = $"scroll{i}";
        }

        for (int i = 0; i < ItemEnchantments.MaxLines; i++)
        {
            names[Line(i)] = $"line{i}";
        }

        for (int i = 0; i < 5; i++)
        {
            names[Choice(i)] = $"choice{i}";
        }

        for (int i = 0; i < 2; i++)
        {
            names[Socket(i)] = $"socket{i}";
        }

        // The bag holds rubies of one level, once they are put there.
        names[Kind(0)] = "kind";
        names[Level(0)] = "level";

        if (this.Window.Widget.Tab == ForgeTab.Combine)
        {
            names.Remove(Kind(0));
            names.Remove(Level(0));
            // The two carried kinds, and the one carried level of the kind that is chosen.
            names[Kind3(0)] = "kind0";
            names[Kind3(1)] = "kind1";
            names[Ring(0)] = "level";
            names[One] = "combine";
            names[All] = "all";
            names[Cut] = "cut";
        }

        (float left, float top) = ForgeAnvilLayout.ComputeOrigin(Width, Height);
        names[SocketLayout.CombineOpenRect(left, top)] = "toCombine";
        names[SocketLayout.ShelfOpenRect(left, top, new ShelfShape(1, 1))] = "toCombine";
        names[ActionButton] = "action";
        names[EnhanceButton] = "action";
        for (int i = 0; i < AttemptChoice.Counts.Length; i++)
        {
            names[Attempts(i)] = $"x{AttemptChoice.Counts[i]}";
        }

        names[Close] = "close";
        (float ox, float oy) = ForgeAnvilLayout.ComputeOrigin(Width, Height);
        RectangleF window = ForgeAnvilLayout.GetWindowRect(ox, oy);
        names[StationSwitchLayout.Button(in window, 0, 2)] = "toCrafting";
        names[StationSwitchLayout.Button(in window, 1, 2)] = "toForge";
        return names;
    }

    private static RectangleF One => At(CombineLayout.OneRect);

    private static RectangleF All => At(CombineLayout.AllRect);

    private static RectangleF Cut => At((ox, oy) => CombineLayout.CutRect(ox, oy, 1));

    private static RectangleF Ring(int place) => At((ox, oy) => CombineLayout.LevelRect(ox, oy, place));

    private static RectangleF Kind3(int place) => At((ox, oy) => CombineLayout.KindRect(ox, oy, place));

    private static RectangleF At(Func<float, float, RectangleF> rect)
    {
        (float ox, float oy) = ForgeAnvilLayout.ComputeOrigin(Width, Height);
        return rect(ox, oy);
    }

    private const string Combine =
        "combine tab: slot -1\n" +
        "combine one: TryCombineGems(1) slot -1\n" +
        "combine all: TryCombineAllGems(Ruby) slot -1\n" +
        "cut: TryCutGem(2) slot -1\n" +
        "keys: tab0 tab1 tab2 tab3 kind0 level combine all cut close toCrafting toForge\n" +
        "sapphire: slot -1\n" +
        "combine without enough gems: slot -1\n" +
        "combine all without enough gems: slot -1\n" +
        "keys: tab0 tab1 tab2 tab3 kind0 kind1 level cut close toCrafting toForge\n" +
        "ruby: slot -1\n" +
        "level I with no gold: slot -1\n" +
        "combine with no gold: slot -1\n" +
        "combine all with no gold: slot -1\n" +
        "keys: tab0 tab1 tab2 tab3 kind0 kind1 level cut close toCrafting toForge\n";

    private const string Enhance =
        "open: slot 36\n" +
        "risky sword: slot 0\n" +
        "action: TryUpgrade(0,0,1) slot 0\n" +
        "scroll chip: slot 0\n" +
        "action: TryUpgrade(0,205,1) slot 0\n" +
        "no scroll chip: slot 0\n" +
        "third piece: slot 1\n" +
        "action: TryUpgrade(1,0,1) slot 1\n" +
        "keys: tab0 tab1 tab2 tab3 piece0 piece1 piece2 scroll-1 scroll0 x1 x10 x100 action close toCrafting toForge\n" +
        "action: TryUpgrade(1,0,1) slot 1\n" +
        "action during the work: slot 1\n" +
        "close: closed\n";

    private const string Enchant =
        "enchant tab: slot 0\n" +
        "action: TryEnchant(0,260) slot 0\n" +
        "cleanse scroll: slot 0\n" +
        "action without a line: slot 0\n" +
        "second line: slot 0\n" +
        "action: TryCleanse(0,263,1) slot 0\n" +
        "keys: tab0 tab1 tab2 tab3 piece0 choice0 choice1 choice2 choice3 choice4 line0 line1 action close toCrafting toForge\n" +
        "reroll scroll, not carried: slot 0\n" +
        "action: slot 0\n";

    private const string Gems =
        "gem tab: slot 0\n" +
        "insert without a gem: TrySetGem(0,0,1) slot 0\n" +
        "ruby: slot 0\n" +
        "insert: TrySetGem(0,0,1) slot 0\n" +
        "set socket: slot 0\n" +
        "remove: TryRemoveGem(0,1) slot 0\n" +
        "keys: tab0 tab1 tab2 tab3 piece0 socket0 socket1 kind level toCombine action close toCrafting toForge\n";

    // A notch of the wheel is one row of the grid: four pieces.
    private const string Wheels =
        "open: slot 36\n" +
        "first piece: slot 36\n" +
        "wheel 2: slot 36\n" +
        "first piece: slot 4\n" +
        "wheel -1: slot 4\n" +
        "first piece: slot 0\n";
}

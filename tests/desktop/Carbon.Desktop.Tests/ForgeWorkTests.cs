// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Linq;
using System.Numerics;
using Carbon.Contracts.Items.Forge;
using Carbon.Desktop.Abstractions.Configuration.Settings;
using Carbon.Desktop.Abstractions.Configuration.Synced;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Desktop.Hud.Crafting.Enhancing;
using Carbon.Desktop.Hud.Crafting.Forge;
using Carbon.Desktop.Hud.Crafting.Gems;
using Carbon.Desktop.Hud.ItemCells.Cards;
using Carbon.Desktop.Hud.ItemCells.Stage;
using Carbon.Desktop.Rendering.Effects.Forge.Sculpting;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Economy.Gems;
using Carbon.Graphics.Batching.Common;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using Carbon.Items.Enhancement;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The forge's work in hand, the one action of its gem tab, its outcome lines and its motions (prompt 324).</summary>
public sealed class ForgeWorkTests : IDisposable
{
    private const int Width = 1280;
    private const int Height = 720;
    private const float Step = 0.1f;

    private readonly SubstituteWorldSession _world = new();
    private readonly SyncedItemCatalog _items = new();
    private readonly ForgeAnvilModalWidget _forge = new();

    public ForgeWorkTests()
    {
        _world.Inner.Items.Returns(_items);
        _world.Inner.IsNearForgeStation().Returns(true);
        _world.Inner.IsNearForgeStation(Arg.Any<float>()).Returns(true);
        _world.Inner.LocalPlayerGold.Returns(1_000_000_000L);
    }

    public void Dispose() => ((IAsyncDisposable)_world).DisposeAsync().AsTask().GetAwaiter().GetResult();

    [Theory]
    [InlineData(EnhancementOutcome.Success, 1)]
    [InlineData(EnhancementOutcome.Downgrade, -1)]
    [InlineData(EnhancementOutcome.Destroyed, 0)]
    public void TheAnswer_IsNotToldBeforeTheLastBlow(EnhancementOutcome outcome, int change)
    {
        ItemSlot sword = this.SwordOnTheAnvil();
        ForgeContext before = this.Look();
        EnhancePlan plan = _forge.Enhance.Plan(in before);
        this.Press();

        _world.Inventory[0] = outcome == EnhancementOutcome.Destroyed ? ItemSlot.Empty : sword with { UpgradeLevel = (byte)(sword.UpgradeLevel + change) };
        _world.Inner.Forge.LastOutcome.Returns(outcome);
        _world.Inner.Forge.ForgeResultSerial.Returns(1U);
        _forge.Update(Step, _world);
        int frames = 0;
        while (_forge.Vfx.IsActive)
        {
            ForgeContext during = this.Look();
            during.Slot.Should().Be(0);
            during.Item.Should().Be(sword, "the grid's cell shows the piece as it was");
            EnhancePlan shown = _forge.Enhance.Plan(in during);
            shown.Level.Should().Be(plan.Level);
            shown.Odds.Should().Be(plan.Odds);
            _forge.Update(Step, _world);
            frames++;
        }

        frames.Should().BeGreaterThan(5);
        ForgeContext after = this.Look();
        if (outcome == EnhancementOutcome.Destroyed)
        {
            after.Slot.Should().Be(-1);
        }
        else
        {
            after.Item.UpgradeLevel.Should().Be((byte)(sword.UpgradeLevel + change));
        }
    }

    [Fact]
    public void ABrokenPiece_LeavesNoOtherChosen_UntilThePlayerPicks()
    {
        ItemSlot sword = this.SwordOnTheAnvil();
        _world.Inventory[1] = sword with { UpgradeLevel = 1 };
        this.Press();
        _world.Inventory[0] = ItemSlot.Empty;
        _world.Inner.Forge.LastOutcome.Returns(EnhancementOutcome.Destroyed);
        _world.Inner.Forge.ForgeResultSerial.Returns(1U);

        for (int i = 0; i < 100; i++)
        {
            _forge.Update(Step, _world);
        }

        this.Look().Slot.Should().Be(-1);

        // The sword left in the bag is now the first cell of the grid.
        (float ox, float oy) = ForgeAnvilLayout.ComputeOrigin(Width, Height);
        _ = _forge.Click(Centre(ForgeAnvilLayout.GetGearCellRect(ox, oy, 0)), _world, Width, Height);

        this.Look().Slot.Should().Be(1);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TheAnswer_IsNotToldOnAnotherTab(bool gems)
    {
        ItemSlot sword = this.SwordOnTheAnvil();
        this.Press();
        this.Destroy();

        _forge.Tab = gems ? ForgeTab.Gems : ForgeTab.Enchant;

        this.Look().Slots[0].Should().Be(sword);
    }

    [Fact]
    public void ClosingDuringTheWork_KeepsThePieceInWorkChosen()
    {
        ItemSlot sword = this.SwordOnTheAnvil();
        _world.Inventory[1] = sword;
        _world.Inventory[0] = sword with { UpgradeLevel = 1 };
        this.PickCell(1);
        this.Press();

        _forge.Forget();
        _ = this.Look();
        _world.Inner.Forge.LastOutcome.Returns(EnhancementOutcome.NoChange);
        _world.Inner.Forge.ForgeResultSerial.Returns(1U);
        this.Finish();

        this.Look().Slot.Should().Be(1);
    }

    [Fact]
    public void ChoosingTheWorkedPieceAgain_StillTellsThatItBroke()
    {
        ItemSlot sword = this.SwordOnTheAnvil();
        _world.Inventory[1] = sword with { UpgradeLevel = 1 };
        this.Press();
        this.PickCell(1);
        this.PickCell(0);

        this.Destroy();
        this.Finish();

        _forge.Work.Broken.Should().Be(sword);
        this.Look().Slot.Should().Be(-1);
    }

    [Fact]
    public void AnOutcomeThatCannotHappen_HasNoLine()
    {
        EnhancementTable table = _items.Rules.Enhancement;
        Span<int> lines = stackalloc int[ForgeOdds.Outcomes];
        for (int level = 0; level < table.MaxLevel; level++)
        {
            ItemSlot sword = new(StarterGameCatalog.IronSword, 1, UpgradeLevel: (byte)level);
            ItemEnhancementRules.TryGetStep(_items.Rules, in sword, out EnhancementStep? step).Should().BeTrue();
            foreach (EnhancementProtection? protection in table.Protections.ToArray().Where(p => p.AppliesTo(step!)).Cast<EnhancementProtection?>().Prepend(null))
            {
                (int Success, int NoChange, int Downgrade, int Destroy) rolled = step!.GetOdds(protection);
                int count = EnhanceChances.OutcomeLines(ForgeOdds.Of(rolled), lines);

                int[] others = [rolled.NoChange, rolled.Downgrade, rolled.Destroy];
                int[] expected = [.. Enumerable.Range(1, others.Length).Where(i => others[i - 1] > 0)];
                lines[..count].ToArray().Should().Equal(expected);
            }
        }
    }

    [Fact]
    public void AStage_DrawsWholeCells()
    {
        StageCanvas.CellOf(new RectangleF(0f, 0f, 160f, 140f)).Should().Be(2f, "the repair window's stage is unchanged");
        StageCanvas.CellOf(ForgeAnvilLayout.GetStageRect(0f, 0f)).Should().Be(3f);
    }

    [Theory]
    [InlineData("empty socket, gem carried", SocketAction.Insert, true)]
    [InlineData("empty socket, no gem", SocketAction.Insert, false)]
    [InlineData("set socket", SocketAction.Remove, true)]
    [InlineData("rough gem", SocketAction.Cut, true)]
    [InlineData("enough gems", SocketAction.Combine, true)]
    [InlineData("too few gems", SocketAction.Combine, false)]
    [InlineData("highest gem", SocketAction.Combine, false)]
    [InlineData("no gold", SocketAction.Insert, false)]
    [InlineData("no forge", SocketAction.Insert, false)]
    public void TheGemTab_NamesOneAction(string situation, SocketAction action, bool enabled)
    {
        uint piece = (uint)Enumerable.Range(1, 2000).First(i => _items.Rules.Gems.GetSocketCount((uint)i) > 0);
        Gem gem = new(1);
        ItemSlot target = new(piece, 1) { Sockets = default(ItemSockets).DrillNext() };
        Gem picked = situation is "empty socket, no gem" ? default : gem;
        _world.Inventory[1] = new ItemSlot(_items.Rules.Gems.ItemOf(gem), 1);
        switch (situation)
        {
            case "set socket":
                target = target with { Sockets = default(ItemSockets).With(0, gem) };
                break;
            case "rough gem":
                target = new ItemSlot(_items.Rules.Gems.RoughGemItemId, 1);
                break;
            case "enough gems":
                target = new ItemSlot(_items.Rules.Gems.ItemOf(gem), (ushort)_items.Rules.Gems.CombineCount);
                break;
            case "too few gems":
                target = new ItemSlot(_items.Rules.Gems.ItemOf(gem), 1);
                break;
            case "highest gem":
                target = new ItemSlot(_items.Rules.Gems.ItemOf(Gem.Of(GemKind.Ruby, Gem.Levels)), 50);
                break;
            case "no gold":
                _world.Inner.LocalPlayerGold.Returns(0L);
                break;
            case "no forge":
                _world.Inner.IsNearForgeStation().Returns(false);
                break;
            default:
                break;
        }

        _world.Inventory[0] = target;
        if (situation is "too few gems")
        {
            _world.Inventory[1] = ItemSlot.Empty;
        }

        GemPlan plan = GemPlanner.Plan(_items.Rules, _world.Inventory, in target, 0, picked, _world);

        plan.Action.Should().Be(action);
        plan.Enabled.Should().Be(enabled);
    }

    [Theory]
    [InlineData(1_000_000L, 3, true)]
    [InlineData(1_000_000L, 0, false)]
    [InlineData(0L, 3, false)]
    public void TheGemTab_OffersTheDrillForASocketNotDrilled(long gold, int bits, bool enabled)
    {
        uint piece = (uint)Enumerable.Range(1, 2000).First(i => _items.Rules.Gems.GetSocketCount((uint)i) == 2);
        ItemSlot target = new(piece, 1) { Sockets = default(ItemSockets).DrillNext() };
        _world.Inventory[0] = target;
        if (bits > 0)
        {
            _world.Inventory[1] = new ItemSlot(_items.Rules.Gems.Drill.BitItemId, (ushort)bits);
        }

        _world.Inner.LocalPlayerGold.Returns(gold);

        GemPlan plan = GemPlanner.Plan(_items.Rules, _world.Inventory, in target, GemPlanner.FirstSocket(_items.Rules, in target), default, _world);
        GemPlan next = GemPlanner.Plan(_items.Rules, _world.Inventory, in target, 1, default, _world);

        plan.Drill.IsOffered.Should().BeFalse("an open socket waits for a gem first");
        next.Drill.IsOffered.Should().BeTrue();
        next.Drill.Chance.Should().Be(_items.Rules.Gems.Drill.ChanceOf(1));
        next.Price.Should().Be(_items.Rules.Gems.Drill.GoldOf(5));
        next.Enabled.Should().Be(enabled);
    }

    [Fact]
    public void TheItemCard_SaysHowManySocketsAreDrilledAndListsOnlyThose()
    {
        uint piece = (uint)Enumerable.Range(1, 2000).First(i => _items.Rules.Gems.GetSocketCount((uint)i) == 2);
        _items.Rules.Items.TryGet(piece, out ItemArchetype? def).Should().BeTrue();
        ItemSlot target = new(piece, 1) { Sockets = default(ItemSockets).DrillNext() };
        ItemCardContent content = new();

        ItemCardDetails.Gems(_items.Rules, def!, in target, content);

        content.Rows.Select(row => row.Text).Where(text => text.Length > 0).Should().Equal(
            GameText.Format("tooltip.sockets", new TextArg("open", 1), new TextArg("max", 2)),
            GameText.Get("tooltip.socket_empty"));
    }

    [Fact]
    public void ReduceMotion_MovesNothing()
    {
        ThingStageMotion.Scale(0.05f, reduceMotion: false).Should().BeGreaterThan(1f);
        ThingStageMotion.Scale(0.05f, reduceMotion: true).Should().Be(1f);
        ForgeNumberMotion.Scale(0.05f, reduceMotion: false).Should().BeGreaterThan(1f);
        ForgeNumberMotion.Scale(0.05f, reduceMotion: true).Should().Be(1f);
        ForgeNumberMotion.Lift(0.05f, reduceMotion: false).Should().BeGreaterThan(0f);
        ForgeNumberMotion.Lift(0.05f, reduceMotion: true).Should().Be(0f);
        GemMotion.Lift(0.02f, reduceMotion: false).Should().BeGreaterThan(0f);
        GemMotion.Lift(0.02f, reduceMotion: true).Should().Be(0f);
        ForgeOddsBar bar = new();
        bar.Step(new ForgeOdds(1000, 0, 0, 0), 0.016f, reduceMotion: false);
        bar.Step(new ForgeOdds(300, 300, 300, 100), 0.016f, reduceMotion: false);
        bar.End(0).Should().BeGreaterThan(300f, "the parts glide");
        bar.Step(new ForgeOdds(300, 300, 300, 100), 0.016f, reduceMotion: true);
        bar.End(0).Should().Be(300f);
    }

    [Fact]
    public void ReduceFlashes_DimsTheFlash()
    {
        ThingStageMotion.Flare(0f, reduceFlashes: true).Should().BeApproximately(ThingStageMotion.Flare(0f, reduceFlashes: false) * 0.35f, 0.001f);
        float full = GemMotion.Light(GemMotion.FallSeconds, reduceMotion: false, reduceFlashes: false);
        ((float)GemMotion.Light(GemMotion.FallSeconds, reduceMotion: false, reduceFlashes: true)).Should().BeApproximately(full * 0.35f, 1f);
    }

    [Fact]
    public void TheGemShownWithoutAPick_IsTheGemSet()
    {
        uint piece = (uint)Enumerable.Range(1, 2000).First(i => _items.Rules.Gems.GetSocketCount((uint)i) > 0);
        _world.Inventory[0] = new ItemSlot(piece, 1) { Sockets = default(ItemSockets).DrillNext() };
        _world.Inventory[1] = new ItemSlot(_items.Rules.Gems.ItemOf(Gem.Of(GemKind.Ruby, 2)), 1);
        _forge.Tab = ForgeTab.Gems;
        _ = _forge.ResolveTargetSlot(_world);
        _forge.Update(Step, _world);
        (float ox, float oy) = ForgeAnvilLayout.ComputeOrigin(Width, Height);

        IForgeRequest? request = _forge.Click(Centre(ForgeAnvilLayout.GetForgeButtonRect(ox, oy)), _world, Width, Height);

        request.Should().BeOfType<SocketRequest>().Which.Should().Be(new SocketRequest(SocketAction.Insert, 0, 0, 1));
    }

    private static Vector2 Centre(RectangleF rect) => new(rect.X + (rect.Width * 0.5f), rect.Y + (rect.Height * 0.5f));

    private ForgeContext Look()
    {
        HudWindowFrame window = new(_world, null, null!, null!, null!, null!, Matrix4x4.Identity, Matrix4x4.Identity, Width, Height, null, 0f, 1f);
        return _forge.Frame(in window, pointerDown: false, reduceFlashes: false, GraphicsQuality.Medium).Forge;
    }

    private void PickCell(int cell)
    {
        (float ox, float oy) = ForgeAnvilLayout.ComputeOrigin(Width, Height);
        _ = _forge.Click(Centre(ForgeAnvilLayout.GetGearCellRect(ox, oy, cell)), _world, Width, Height);
    }

    private void Destroy()
    {
        _world.Inventory[0] = ItemSlot.Empty;
        _world.Inner.Forge.LastOutcome.Returns(EnhancementOutcome.Destroyed);
        _world.Inner.Forge.ForgeResultSerial.Returns(1U);
    }

    private void Finish()
    {
        for (int i = 0; i < 100; i++)
        {
            _forge.Update(Step, _world);
        }
    }

    private void Press()
    {
        // A frame has run, as in the game: the answer that follows is a new one.
        _forge.Update(Step, _world);
        (float ox, float oy) = ForgeAnvilLayout.ComputeOrigin(Width, Height);
        _ = _forge.Click(Centre(ForgeAnvilLayout.GetForgeButtonRect(ox, oy)), _world, Width, Height).Should().BeOfType<EnhanceRequest>();
        _forge.Sent();
    }

    // A sword high enough to drop or break, with what its next level takes.
    private ItemSlot SwordOnTheAnvil()
    {
        ItemSlot sword = new(StarterGameCatalog.IronSword, 1, UpgradeLevel: _items.Rules.Enhancement.DestroyMinLevel);
        ItemEnhancementRules.TryGetStep(_items.Rules, in sword, out EnhancementStep? step).Should().BeTrue();
        _world.Inventory[0] = sword;
        for (int i = 0; i < step!.Materials.Length; i++)
        {
            _world.Inventory[10 + i] = new ItemSlot(step.Materials[i].ItemId, (ushort)step.Materials[i].Quantity);
        }

        _ = _forge.ResolveTargetSlot(_world);
        return sword;
    }
}

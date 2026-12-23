// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Items;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Items.Tower;

namespace Carbon.Desktop.Hud.Tower;

/// <summary>
/// The Tower Keeper's window (ADR-095): the best floor, the floors a run may start on, and this week's milestone rewards.
/// Everything shown comes from the server's last reply.
/// </summary>
internal sealed class TowerModalWidget
{
    private readonly CachedLabel<(int Floor, int Version)> _best = new();
    private readonly CachedLabel<int>[] _floors = CachedLabel<int>.Rows(TowerRules.MilestoneCount);
    private readonly CachedLabel<(int Floor, int Gold, int Version)>[] _titles = CachedLabel<(int Floor, int Gold, int Version)>.Rows(TowerRules.MilestoneCount);
    private readonly (uint First, int FirstCount, uint Second, int SecondCount, int Version)[] _itemKeys =
        new (uint, int, uint, int, int)[TowerRules.MilestoneCount];
    private readonly string?[] _itemLines = new string?[TowerRules.MilestoneCount];

    /// <summary>The floor of start button <paramref name="index"/>.</summary>
    public static int StartFloor(int index) => 1 + (index * TowerRules.MilestoneFloors);

    /// <summary>The command a click asks for, if any.</summary>
    /// <param name="view">The server's state.</param>
    /// <param name="panel">The window rectangle.</param>
    /// <param name="mouse">The click.</param>
    /// <param name="floor">The floor to start on or to claim.</param>
    /// <returns><see cref="TowerAction.Enter"/>, <see cref="TowerAction.Claim"/>, or <see cref="TowerAction.Query"/> for nothing.</returns>
    public static TowerAction HitTest(in TowerView view, in RectangleF panel, Vector2 mouse, out byte floor)
    {
        floor = 0;
        if (!view.HasProgress)
        {
            return TowerAction.Query;
        }

        for (int i = 0; i < TowerRules.MilestoneCount; i++)
        {
            if (TowerWindowLayout.Start(in panel, i).Contains(mouse) && TowerRules.CanStartAt(StartFloor(i), view.HighestFloor))
            {
                floor = (byte)StartFloor(i);
                return TowerAction.Enter;
            }

            RectangleF row = TowerWindowLayout.Row(in panel, i);
            if (TowerWindowLayout.Claim(in row).Contains(mouse) && CanClaim(in view, i))
            {
                floor = (byte)((i + 1) * TowerRules.MilestoneFloors);
                return TowerAction.Claim;
            }
        }

        return TowerAction.Query;
    }

    /// <summary>Draws the window on the shared frame (docs/art/hud-ui.md).</summary>
    public void Render(
        SpriteBatch spriteBatch,
        GeometryBatch geometryBatch,
        NineSliceUiSkin skin,
        BitmapFont font,
        Matrix4x4 screenProj,
        IWorldReadModel world,
        int viewportWidth,
        int viewportHeight,
        Vector2? mouse,
        bool pointerDown)
    {
        ArgumentNullException.ThrowIfNull(spriteBatch);
        ArgumentNullException.ThrowIfNull(geometryBatch);
        ArgumentNullException.ThrowIfNull(skin);
        ArgumentNullException.ThrowIfNull(world);
        TowerView view = world.Tower;
        RectangleF panel = TowerWindowLayout.Panel(viewportWidth, viewportHeight);

        spriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: screenProj);
        DrawSkin(spriteBatch, skin, in view, in panel, mouse, pointerDown);
        spriteBatch.End();

        geometryBatch.Begin(screenProj);
        UiWindowFrame.DrawCloseGlyph(geometryBatch, in panel);
        geometryBatch.End();

        spriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: screenProj);
        this.DrawText(spriteBatch, font, world, in view, in panel);
        spriteBatch.End();
    }

    internal static bool CanClaim(in TowerView view, int index) =>
        view.HighestFloor >= (index + 1) * TowerRules.MilestoneFloors && (view.ClaimedMask & (1 << index)) == 0;

    private static void DrawSkin(SpriteBatch spriteBatch, NineSliceUiSkin skin, in TowerView view, in RectangleF panel, Vector2? mouse, bool pointerDown)
    {
        RectangleF close = TowerWindowLayout.Close(in panel);
        UiWindowFrame.Draw(spriteBatch, skin, in panel, UiButton.Resolve(in close, mouse, pointerDown));
        for (int i = 0; i < TowerRules.MilestoneCount; i++)
        {
            RectangleF start = TowerWindowLayout.Start(in panel, i);
            bool open = view.HasProgress && TowerRules.CanStartAt(StartFloor(i), view.HighestFloor);
            UiButton.Draw(spriteBatch, skin, in start, UiButtonKind.Primary, UiButton.Resolve(in start, mouse, pointerDown, open));

            RectangleF row = TowerWindowLayout.Row(in panel, i);
            UiSurface.DrawCard(spriteBatch, skin, in row);
            RectangleF claim = TowerWindowLayout.Claim(in row);
            bool claimable = view.HasProgress && CanClaim(in view, i);
            UiButton.Draw(spriteBatch, skin, in claim, UiButtonKind.Primary, UiButton.Resolve(in claim, mouse, pointerDown, claimable));
        }
    }

    private void DrawText(SpriteBatch spriteBatch, BitmapFont font, IWorldReadModel world, in TowerView view, in RectangleF panel)
    {
        ColorRgba outline = UiPalette.TextOutline;
        int version = GameText.Current.Version;
        float width = panel.Width - 40f;
        UiWindowFrame.DrawTitle(spriteBatch, font, GameText.Get("tower.title"), panel.X + 16f, panel.Y, width - 40f);
        RectangleF status = TowerWindowLayout.Status(in panel);
        if (!view.HasProgress)
        {
            string waiting = view.Error == TowerError.None ? GameText.Get("tower.loading") : ErrorText(view.Error);
            NineSliceUiSkin.DrawCenteredText(spriteBatch, font, waiting, in status, UiPalette.TextMuted, outline, UiMetrics.BodyScale);
            return;
        }

        string best = _best.Get((view.HighestFloor, version), static k => GameText.Format("tower.best", new TextArg("floor", k.Floor)));
        NineSliceUiSkin.DrawTruncatedOutlinedString(spriteBatch, font, best, new Vector2(panel.X + 20f, panel.Y + 48f), width, UiPalette.TextPrimary, outline, UiMetrics.BodyScale);
        NineSliceUiSkin.DrawTruncatedOutlinedString(spriteBatch, font, GameText.Get("tower.start"), new Vector2(panel.X + 20f, panel.Y + 72f), width, UiPalette.TextMuted, outline, UiMetrics.CaptionScale);

        ReadOnlySpan<int> golds = view.RewardGolds.Span;
        ReadOnlySpan<ushort> ids = view.RewardItemIds.Span;
        ReadOnlySpan<ushort> counts = view.RewardItemCounts.Span;
        for (int i = 0; i < TowerRules.MilestoneCount && i < golds.Length && (i * 2) + 1 < ids.Length && (i * 2) + 1 < counts.Length; i++)
        {
            RectangleF start = TowerWindowLayout.Start(in panel, i);
            string number = _floors[i].Get(StartFloor(i), static k => k.ToString(System.Globalization.CultureInfo.InvariantCulture));
            bool open = TowerRules.CanStartAt(StartFloor(i), view.HighestFloor);
            NineSliceUiSkin.DrawCenteredText(spriteBatch, font, number, in start, open ? UiPalette.TextPrimary : UiPalette.TextDisabled, outline, UiMetrics.BodyScale);

            RectangleF row = TowerWindowLayout.Row(in panel, i);
            int floor = (i + 1) * TowerRules.MilestoneFloors;
            string title = _titles[i].Get(
                (floor, golds[i], version),
                static k => GameText.Format("tower.milestone", new TextArg("floor", k.Floor), new TextArg("gold", k.Gold)));
            float textWidth = TowerWindowLayout.Claim(in row).X - row.X - 16f;
            NineSliceUiSkin.DrawTruncatedOutlinedString(spriteBatch, font, title, new Vector2(row.X + 10f, row.Y + 5f), textWidth, UiPalette.TextWarm, outline, UiMetrics.BodyScale);
            (uint, int, uint, int, int) key = (ids[i * 2], counts[i * 2], ids[(i * 2) + 1], counts[(i * 2) + 1], version);
            if (ids[i * 2] != 0)
            {
                // The names come from the world's catalog, so the line is rebuilt only when the reward or the locale changes.
                if (_itemLines[i] is not { } names || _itemKeys[i] != key)
                {
                    names = ItemLine(world, key.Item1, key.Item2, key.Item3, key.Item4);
                    _itemLines[i] = names;
                    _itemKeys[i] = key;
                }

                NineSliceUiSkin.DrawTruncatedOutlinedString(spriteBatch, font, names, new Vector2(row.X + 10f, row.Y + 23f), textWidth, UiPalette.TextPrimary, outline, UiMetrics.CaptionScale);
            }

            RectangleF claim = TowerWindowLayout.Claim(in row);
            bool claimed = (view.ClaimedMask & (1 << i)) != 0;
            string action = GameText.Get(claimed ? "tower.claimed" : view.HighestFloor >= floor ? "tower.claim" : "tower.locked");
            NineSliceUiSkin.DrawCenteredText(spriteBatch, font, action, in claim, CanClaim(in view, i) ? UiPalette.TextPrimary : UiPalette.TextDisabled, outline, UiMetrics.BodyScale);
        }

        string footer = view.Error == TowerError.None ? GameText.Get("tower.weekly") : ErrorText(view.Error);
        NineSliceUiSkin.DrawCenteredText(spriteBatch, font, footer, in status, view.Error == TowerError.None ? UiPalette.TextMuted : UiPalette.TextWarm, outline, UiMetrics.CaptionScale);
    }

    private static string ItemLine(IWorldReadModel world, uint first, int firstCount, uint second, int secondCount)
    {
        string line = GameText.Format("tower.reward_item", new TextArg("count", firstCount), new TextArg("item", world.Items.GetDisplayName(first)));
        return second == 0
            ? line
            : line + ", " + GameText.Format("tower.reward_item", new TextArg("count", secondCount), new TextArg("item", world.Items.GetDisplayName(second)));
    }

    private static string ErrorText(TowerError error) => GameText.Get(error switch
    {
        TowerError.OutOfRange => "tower.error.out_of_range",
        TowerError.Full => "tower.error.full",
        TowerError.FloorLocked => "tower.error.floor_locked",
        TowerError.NotReached => "tower.error.not_reached",
        TowerError.AlreadyClaimed => "tower.error.already_claimed",
        TowerError.InventoryFull => "tower.error.inventory_full",
        TowerError.WalletCapReached => "tower.error.wallet_cap",
        TowerError.BagFrozen => "tower.error.bag_frozen",
        TowerError.Unavailable => "tower.error.unavailable",
        TowerError.InvalidRequest or TowerError.None or _ => "tower.error.invalid",
    });
}

// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.World.Ports;
using System;
using System.Numerics;
using Carbon.Contracts.Items.Mail;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Mail;
using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Desktop.Hud.ItemCells;
using Carbon.Desktop.Ui.Controls.Text;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.Ui.Skin.Elements;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Hud.Social.Mail;

/// <summary>
/// The opened letter as a page: the sender large with Reply beside, the message, and at the foot the parcel on its shelf
/// with one button, ember Claim while there is something to take and a plain Delete, in another place, afterwards.
/// </summary>
internal sealed class MailLetterCard
{
    private readonly IWorldInventoryView _inventory;

    internal MailLetterCard(IWorldInventoryView inventory) => _inventory = inventory;

    private const float Rise = 12f;

    private static readonly ColorRgba s_shelf = new(255, 255, 255, 8);

    // The shelf as it is seen: the window, the card and the shelf laid over each other.
    private static readonly ColorRgba s_shelfSeen = new(32, 35, 44, 255);

    private readonly ItemCellState[] _cells = new ItemCellState[MailLimits.MaxItems];
    private int _count;
    private float _rising = 1f;
    private long _gold;

    /// <summary>Reads the parcel: what the letter holds, or what it held while that rises away.</summary>
    public void Read(in HudWindowFrame f, in MailLayout layout, MailEntry? opened, MailMoments moments)
    {
        bool taken = opened is { HasContents: false } && moments.Claimed == opened.Id;
        _rising = taken ? moments.Rising(f.AnimTime) : 1f;
        bool fading = taken && _rising < 1f;
        _count = opened is null ? 0 : Math.Min(fading ? moments.Taken.Count : opened.Items.Count, _cells.Length);
        _gold = opened is null ? 0L : fading ? moments.TakenGold : opened.Gold;
        CellGrid grid = layout.Attachments;
        for (int i = 0; i < _count; i++)
        {
            _cells[i] = ItemCellState.Of(_inventory.Items.Rules, fading ? moments.Taken[i] : opened!.Items[i]) with
            {
                Hover = !fading && f.Mouse is { } at && grid.SlotRect(i).Contains(at),
            };
        }
    }

    public void DrawSkin(in HudWindowFrame f, in MailLayout layout, MailEntry opened, bool pointerDown)
    {
        RectangleF shelf = layout.Shelf;
        f.Skin.DrawFill(f.SpriteBatch, in shelf, s_shelf);
        this.Lifted(in layout, f.ReduceMotion).Draw(f.SpriteBatch, f.Skin, _cells.AsSpan(0, _count));
        if (_gold > 0L)
        {
            MoneyText.DrawSign(f.SpriteBatch, f.Skin, GoldAt(layout.LetterGold), diamond: false);
        }

        // A letter from the game has nobody to answer.
        if (opened.Sender.Length > 0)
        {
            RectangleF reply = layout.Reply;
            UiButton.Draw(f.SpriteBatch, f.Skin, in reply, UiButtonKind.Secondary, UiButton.Resolve(in reply, f.Mouse, pointerDown));
        }

        // Delete lies where the parcel was: it comes when the parcel has gone.
        if (_rising >= 1f)
        {
            RectangleF action = Action(in layout, opened);
            UiButton.Draw(
                f.SpriteBatch, f.Skin, in action, opened.HasContents ? UiButtonKind.Primary : UiButtonKind.Secondary,
                UiButton.Resolve(in action, f.Mouse, pointerDown));
        }
    }

    public void DrawIcons(in HudWindowFrame f, in MailLayout layout)
    {
        // The things rise with their cells and are gone at the end of the moment.
        if (_rising < 1f)
        {
            this.Lifted(in layout, f.ReduceMotion).DrawIcons(f.Geometry, f.Art, _cells.AsSpan(0, _count), f.AnimTime, f.Quality);
        }
        else
        {
            layout.Attachments.DrawIcons(f.Geometry, f.Art, _cells.AsSpan(0, _count), f.AnimTime, f.Quality);
        }
    }

    public void DrawText(in HudWindowFrame f, in MailLayout layout, MailViewState view, MailEntry opened, bool pointerDown)
    {
        RectangleF card = layout.Detail;
        float x = card.X + UiMetrics.CardInset;
        MailWords.At(in f, view.Labels.From, x, card.Y + 10f, UiPalette.TextWarm, UiMetrics.TitleScale);
        MailWords.At(in f, view.Labels.Time, x, card.Y + 36f, UiPalette.TextMuted, UiMetrics.CaptionScale);
        for (int i = 0; i < view.Labels.Body.Count; i++)
        {
            MailWords.At(in f, view.Labels.Body[i], x, layout.Body.Y + (i * 20f), UiPalette.TextPrimary);
        }

        this.Lifted(in layout, f.ReduceMotion).DrawText(f.SpriteBatch, f.Skin, f.Fonts, _cells.AsSpan(0, _count));
        if (_gold > 0L)
        {
            MoneyText.DrawText(f.SpriteBatch, f.Skin, f.Font, _gold, GoldAt(layout.LetterGold), diamond: false);
        }

        if (_rising < 1f)
        {
            this.Veil(in f, in layout);
        }

        if (opened.Sender.Length > 0)
        {
            RectangleF reply = layout.Reply;
            UiButton.DrawLabel(f.SpriteBatch, f.Font, GameText.Get("mail.reply"), in reply, UiButton.Resolve(in reply, f.Mouse, pointerDown));
        }

        if (!opened.HasContents && view.Moments.Claimed == opened.Id && _rising >= 1f)
        {
            MailWords.Center(in f, GameText.Get("mail.claimed_mark"), layout.Claim, UiPalette.SuccessText);
        }

        if (_rising >= 1f)
        {
            RectangleF action = Action(in layout, opened);
            UiButton.DrawLabel(
                f.SpriteBatch, f.Font, GameText.Get(opened.HasContents ? "mail.claim" : "mail.delete"), in action,
                UiButton.Resolve(in action, f.Mouse, pointerDown));
        }
    }

    /// <summary>The one button the opened letter has.</summary>
    public static RectangleF Action(in MailLayout layout, MailEntry opened) => opened.HasContents ? layout.Claim : layout.Delete;

    // A cell has no opacity of its own, so the card is laid back over what leaves, a little more each frame.
    private void Veil(in HudWindowFrame f, in MailLayout layout)
    {
        ColorRgba veil = s_shelfSeen.WithAlpha((byte)(255f * _rising));
        CellGrid grid = this.Lifted(in layout, f.ReduceMotion);
        for (int i = 0; i < _count; i++)
        {
            RectangleF cell = grid.SlotRect(i);
            f.Skin.DrawFill(f.SpriteBatch, new RectangleF(cell.X - 2f, cell.Y - 2f, cell.Width + 4f, cell.Height + 4f), veil);
        }

        if (_gold > 0L)
        {
            f.Skin.DrawFill(f.SpriteBatch, layout.LetterGold, veil);
        }
    }

    // While they are taken the cells rise and fade; with Reduce Motion they only fade.
    private CellGrid Lifted(in MailLayout layout, bool reduceMotion)
    {
        CellGrid grid = layout.Attachments;
        return _rising < 1f && !reduceMotion ? grid with { Origin = grid.Origin - new Vector2(0f, MathF.Round(Rise * _rising)) } : grid;
    }

    private static Vector2 GoldAt(in RectangleF line) => new(line.X, line.Y + (line.Height * 0.5f));
}

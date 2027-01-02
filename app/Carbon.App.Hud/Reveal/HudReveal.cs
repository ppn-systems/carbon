// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.App.Hud.Common.Frames;
using Carbon.App.Hud.ItemCells.Cards;

namespace Carbon.App.Hud.Reveal;

/// <summary>
/// The HUD's one reveal. A feature that draws something hands it the picture of what is opened, its name, what was won
/// and the pictures to roll past; everything else — the window, the timing, the sounds, the presses — is the same for all.
/// </summary>
public sealed class HudReveal
{
    private readonly RevealPainter _painter;
    private readonly Func<ushort, byte> _rarityOf;
    private readonly Func<ushort, string> _nameOf;
    private readonly Func<bool> _reducesMotion;

    /// <summary>Initializes a new instance of the <see cref="HudReveal"/> class.</summary>
    /// <param name="nameOf">An item's name in the player's language.</param>
    /// <param name="rarityOf">An item's rarity as a number that grows with it.</param>
    /// <param name="reducesMotion">Whether the player reduces motion.</param>
    /// <param name="card">The item card of a hovered cell.</param>
    internal HudReveal(Func<ushort, string> nameOf, Func<ushort, byte> rarityOf, Func<bool> reducesMotion, ItemCardPopup card)
    {
        _painter = new RevealPainter(card);
        _nameOf = nameOf;
        _rarityOf = rarityOf;
        _reducesMotion = reducesMotion;
    }

    // The keyboard's place among the buttons, and the set of buttons it was taken in.
    private int _focus = -1;
    private (uint Shown, bool Rolling) _focusedIn;

    internal RevealShow Show { get; } = new();

    /// <summary>
    /// Gets or sets whether something covers the whole screen. A held reveal waits behind it: its clock stands and presses
    /// do nothing to it, so it is not over before it was seen.
    /// </summary>
    internal bool IsHeld { get; set; }

    /// <summary>Gets the button the keyboard is on: 0 shows all or closes, 1 asks for the next draw, -1 none.</summary>
    internal int Focus => _focusedIn == (this.Show.Shown, this.Show.IsRolling) && _focus < this.Buttons ? _focus : -1;

    // The button of the next draw is there only once everything is shown and the feature says there is one.
    private int Buttons => !this.Show.IsRolling && this.Show.Content?.Repeat is { CanRepeat: true } ? 2 : 1;

    /// <summary>Gets whether a reveal is on screen, which then takes the mouse buttons and the close key.</summary>
    public bool IsOpen => this.Show.IsOpen;

    /// <summary>Gets whether things are still coming onto the stage.</summary>
    public bool IsRolling => this.Show.IsRolling;

    /// <summary>Gets whether a press or the close key is the reveal's; not while it is going.</summary>
    public bool TakesPresses => this.Show.IsOpen && !this.Show.IsLeaving;

    /// <summary>Reveals what was won.</summary>
    /// <param name="source">The item whose picture stands on the stage before it bursts.</param>
    /// <param name="title">Its name, in the player's language.</param>
    /// <param name="prizes">What was won; the rarest is shown last.</param>
    /// <param name="passing">The items whose pictures roll past; may be empty. Never a chance.</param>
    /// <param name="repeat">Asks for the next draw, for a feature that can.</param>
    internal void Open(
        ushort source, string title, ReadOnlySpan<RevealPrize> prizes, ReadOnlySpan<ushort> passing, IRevealRepeat? repeat = null) =>
        this.Show.Show(new RevealContent(source, title, prizes, _rarityOf, passing, repeat), _reducesMotion());

    /// <summary>A mouse press while it is open; <paramref name="point"/> is in canvas units.</summary>
    internal void Press(Vector2 point, int viewportWidth, int viewportHeight)
    {
        _focus = -1;
        if (this.Show.Content is not null && !this.IsHeld)
        {
            RevealLayout layout = new(viewportWidth, viewportHeight, this.Show.Timeline.Count);
            this.Show.Press(layout.Again.Contains(in point));
        }
    }

    /// <summary>Tab walks the buttons, backwards with Shift.</summary>
    internal void MoveFocus(bool backwards)
    {
        int count = this.Buttons;
        int at = this.Focus;
        _focus = at < 0 ? (backwards ? count - 1 : 0) : (at + (backwards ? count - 1 : 1)) % count;
        _focusedIn = (this.Show.Shown, this.Show.IsRolling);
    }

    /// <summary>Enter presses the focused button; with none it shows all or closes, and asks for nothing.</summary>
    public void Confirm()
    {
        if (!this.IsHeld)
        {
            this.Show.Press(onRepeat: this.Focus == 1);
        }
    }

    /// <summary>The jump key: a press away from the buttons.</summary>
    public void Skip()
    {
        if (!this.IsHeld)
        {
            this.Show.Press(onRepeat: false);
        }
    }

    /// <summary>
    /// How many of item <paramref name="itemId"/> have been won and not yet shown. Whatever draws what the player holds
    /// leaves that many out, so that it gives nothing away; what is really held is not changed.
    /// </summary>
    public int StillHidden(ushort itemId) => this.Show.StillHidden(itemId);

    /// <summary>The close key.</summary>
    public void Escape()
    {
        if (!this.IsHeld)
        {
            this.Show.Escape();
        }
    }

    /// <summary>Takes it down at once.</summary>
    public void Clear() => this.Show.Clear();

    /// <summary>Draws it, over every window.</summary>
    internal void Draw(in WindowFrame frame) => _painter.Draw(in frame, this.Show, _nameOf, this.Focus);
}

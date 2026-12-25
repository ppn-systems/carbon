// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Hud.Bounties;
using Carbon.Desktop.Hud.Crafting;

namespace Carbon.Desktop.Hud.Elements;

/// <summary>
/// Which of the column's cards end above the hotbar. They are laid out in order: a pinned recipe that does not fit shrinks
/// to its title line, and when that does not fit either the last card that shows says how many more there are. Every pass
/// that draws reads the same answer, and working it out allocates nothing.
/// </summary>
internal sealed class HudColumnFit
{
    private readonly float[] _fullHeights = new float[CharacterMarks.MaxPins];
    private readonly HudPinShape[] _shapes = new HudPinShape[CharacterMarks.MaxPins];
    private int _pins;
    private int _bounties;
    private bool _hasDeadline;

    /// <summary>Gets the height of the pinned recipes' card; 0 while none of them shows.</summary>
    public float PinnedHeight { get; private set; }

    /// <summary>Gets where the bounty rows start.</summary>
    public float BountyTop { get; private set; }

    /// <summary>Gets how many bounty rows show.</summary>
    public int BountyRows { get; private set; }

    /// <summary>Gets whether the plate of the claim's deadline shows under the rows.</summary>
    public bool DeadlineShown { get; private set; }

    /// <summary>Gets how many pinned recipes, bounties and plates of a deadline do not show.</summary>
    public int More { get; private set; }

    /// <summary>Gets the top of the title line that says <see cref="More"/>: the last card that shows.</summary>
    public float NoteTop { get; private set; }

    /// <summary>Gets the pinned recipe whose title line says <see cref="More"/>, or -1.</summary>
    public int NotePin { get; private set; } = -1;

    /// <summary>Takes the height of each pinned recipe when it shows in full.</summary>
    public void SetPins(ReadOnlySpan<float> fullHeights)
    {
        _pins = Math.Min(fullHeights.Length, _fullHeights.Length);
        fullHeights[.._pins].CopyTo(_fullHeights);
    }

    /// <summary>Takes how many bounty rows there are and whether a deadline sits under them.</summary>
    public void SetBounties(int rows, bool hasDeadline)
    {
        _bounties = rows;
        _hasDeadline = hasDeadline;
    }

    /// <summary>Gets how the pinned recipe <paramref name="index"/> shows.</summary>
    public HudPinShape Pin(int index) => _shapes[index];

    /// <summary>
    /// Lays the cards out from <paramref name="top"/> down to <paramref name="floor"/>. <paramref name="cardAboveTop"/> is the
    /// top of the card above them, which says what is missing when none of them shows.
    /// </summary>
    public void Arrange(float top, float floor, float cardAboveTop)
    {
        float room = floor - top;
        float used = PinnedTrackerWidget.Padding * 2f;
        int shown = 0;
        this.NotePin = -1;
        this.NoteTop = cardAboveTop + HudColumnMoreNote.Inset;
        for (; shown < _pins; shown++)
        {
            HudPinShape shape = used + _fullHeights[shown] <= room ? HudPinShape.Full
                : used + PinnedTrackerWidget.TitleHeight <= room ? HudPinShape.Title
                : HudPinShape.Hidden;
            if (shape == HudPinShape.Hidden)
            {
                break;
            }

            _shapes[shown] = shape;
            this.NotePin = shown;
            this.NoteTop = top + used - PinnedTrackerWidget.Padding;
            used += shape == HudPinShape.Full ? _fullHeights[shown] : PinnedTrackerWidget.TitleHeight;
        }

        _shapes.AsSpan(shown).Clear();
        this.PinnedHeight = shown > 0 ? used : 0f;
        this.BountyTop = top + (shown > 0 ? used + HudColumnLayout.Gap : 0f);
        const float Pitch = BountyTrackerWidget.CardHeight + HudColumnLayout.Gap;

        // Nothing shows under a card that is missing.
        this.BountyRows = shown < _pins ? 0 : Math.Clamp((int)MathF.Floor((floor - this.BountyTop + HudColumnLayout.Gap) / Pitch), 0, _bounties);
        this.DeadlineShown = _hasDeadline && this.BountyRows > 0 && this.BountyRows == _bounties
            && this.BountyTop + (this.BountyRows * Pitch) + BountyTrackerWidget.ExpiryHeight <= floor;
        this.More = _pins - shown + _bounties - this.BountyRows;
        if (_hasDeadline && _bounties > 0 && this.BountyRows == _bounties && !this.DeadlineShown)
        {
            this.More++;
        }

        if (this.BountyRows > 0)
        {
            this.NotePin = -1;
            this.NoteTop = this.BountyTop + ((this.BountyRows - 1) * Pitch) + HudColumnMoreNote.Inset;
        }
    }
}

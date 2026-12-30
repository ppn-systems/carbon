// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Hud.Bounties;
using Carbon.Desktop.Hud.Common;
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
    private readonly float[] _bountyHeights = new float[BountyBoardLayout.MaxSlots];
    private readonly float[] _bountyTops = new float[BountyBoardLayout.MaxSlots];
    private int _pins;
    private int _bounties;

    /// <summary>Gets the height of the pinned recipes' card; 0 while none of them shows.</summary>
    public float PinnedHeight { get; private set; }

    /// <summary>Gets where the bounty rows start.</summary>
    public float BountyTop { get; private set; }

    /// <summary>Gets how many bounty rows show.</summary>
    public int BountyRows { get; private set; }

    /// <summary>Gets whether the plate that says the contract waits shows under the rows.</summary>
    public bool WaitsShown { get; private set; }

    /// <summary>Gets how many pinned recipes, bounties and such plates do not show.</summary>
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

    /// <summary>Takes the height of each bounty row.</summary>
    public void SetBounties(ReadOnlySpan<float> heights)
    {
        _bounties = Math.Min(heights.Length, _bountyHeights.Length);
        heights[.._bounties].CopyTo(_bountyHeights);
    }

    /// <summary>Gets the top of the shown bounty row <paramref name="row"/>.</summary>
    public float BountyRowTop(int row) => _bountyTops[row];

    /// <summary>Gets the height of the bounty row <paramref name="row"/>.</summary>
    public float BountyRowHeight(int row) => _bountyHeights[row];

    /// <summary>Gets where the plate that says the contract waits starts.</summary>
    public float WaitsTop { get; private set; }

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
        // Nothing shows under a card that is missing.
        int rows = 0;
        float next = this.BountyTop;
        while (shown >= _pins && rows < _bounties && next + _bountyHeights[rows] <= floor)
        {
            _bountyTops[rows] = next;
            next += _bountyHeights[rows] + HudColumnLayout.Gap;
            rows++;
        }

        this.BountyRows = rows;
        this.WaitsTop = next;
        this.WaitsShown = rows > 0 && rows == _bounties && next + BountyTrackerWidget.WaitsHeight <= floor;
        this.More = _pins - shown + _bounties - rows;
        if (_bounties > 0 && rows == _bounties && !this.WaitsShown)
        {
            this.More++;
        }

        if (rows > 0)
        {
            this.NotePin = -1;
            this.NoteTop = _bountyTops[rows - 1] + HudColumnMoreNote.Inset;
        }
    }
}

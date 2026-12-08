// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Ui.Menu.Forms.Character;

/// <summary>
/// Canvas rectangles of the hero roster and character creator (<c>CharacterSelectScene</c>), in UI canvas units: the
/// main window centred on the canvas, the roster slots on the left, the hero stage in the middle, the dossier on the
/// right, and the status line along the bottom. The scene lays out and hit-tests from the same rectangles.
/// </summary>
internal static class CharacterSelectLayout
{
    /// <summary>Main window width.</summary>
    internal const float PanelWidth = 920f;

    /// <summary>Main window height.</summary>
    internal const float PanelHeight = 580f;

    /// <summary>Vertical distance between two roster slots.</summary>
    internal const float SlotPitch = 84f;

    /// <summary>Left edge of a slot's name and level, from the slot's left edge.</summary>
    internal const float SlotTextInset = 70f;

    /// <summary>Height the stage draws the character at: about three times its height in the world.</summary>
    internal const float StageCharacterHeight = 230f;

    /// <summary>Where the hero's feet stand on the pedestal, from the stage card's top.</summary>
    private const float StageFeetY = 350f;

    /// <summary>Gets the main window's top-left corner for a canvas.</summary>
    /// <param name="canvasWidth">Canvas width.</param>
    /// <param name="canvasHeight">Canvas height.</param>
    /// <returns>The origin every other rectangle is placed from.</returns>
    internal static Vector2 GetOrigin(int canvasWidth, int canvasHeight) =>
        new(MathF.Floor((canvasWidth - PanelWidth) * 0.5f), MathF.Floor((canvasHeight - PanelHeight) * 0.5f) + 10f);

    /// <summary>Gets the main window.</summary>
    internal static RectangleF GetPanelRect(Vector2 origin) => new(origin.X, origin.Y, PanelWidth, PanelHeight);

    /// <summary>Gets the header title's position.</summary>
    internal static Vector2 GetHeaderPosition(Vector2 origin) => new(origin.X + 22f, origin.Y + 18f);

    /// <summary>Gets the hero stage card in the middle.</summary>
    internal static RectangleF GetStageCardRect(Vector2 origin) => new(origin.X + 308f, origin.Y + 68f, 268f, 452f);

    /// <summary>Gets the dossier (roster) or name and create (creator) card on the right.</summary>
    internal static RectangleF GetRightCardRect(Vector2 origin) => new(origin.X + 592f, origin.Y + 68f, 306f, 452f);

    /// <summary>Gets the status line along the bottom.</summary>
    internal static RectangleF GetStatusRect(Vector2 origin) => new(origin.X + 22f, origin.Y + PanelHeight - 46f, PanelWidth - 44f, 30f);

    /// <summary>Gets the Back button at the top right.</summary>
    internal static RectangleF GetBackButtonRect(Vector2 origin) => new(origin.X + PanelWidth - 122f, origin.Y + 14f, 100f, 34f);

    /// <summary>Gets roster slot <paramref name="index"/>.</summary>
    internal static RectangleF GetSlotRect(Vector2 origin, int index) => new(origin.X + 22f, origin.Y + 68f + (index * SlotPitch), 270f, 76f);

    /// <summary>Gets the portrait frame inside a roster slot.</summary>
    internal static RectangleF GetSlotPortraitRect(in RectangleF slot) => new(slot.X + 10f, slot.Y + 12f, 52f, 52f);

    /// <summary>Gets the centre of a roster slot's portrait (the hero, or the "+" of an empty slot).</summary>
    internal static Vector2 GetSlotPortraitCenter(in RectangleF slot) => new(slot.X + 36f, slot.Y + 38f);

    /// <summary>Gets the New Character button under the roster.</summary>
    internal static RectangleF GetNewCharacterButtonRect(Vector2 origin) => new(origin.X + 22f, origin.Y + 476f, 270f, 44f);

    /// <summary>Gets the Enter World button at the foot of the dossier.</summary>
    internal static RectangleF GetEnterWorldButtonRect(Vector2 origin) => new(origin.X + 608f, origin.Y + 460f, 274f, 46f);

    /// <summary>Gets the stage's turn-left (<paramref name="right"/> false) or turn-right button.</summary>
    internal static RectangleF GetTurnButtonRect(Vector2 origin, bool right) => new(origin.X + (right ? 448f : 324f), origin.Y + 472f, 112f, 32f);

    /// <summary>Gets where the stage hero's feet stand: the top of the pedestal.</summary>
    internal static Vector2 GetStageFeet(in RectangleF stageCard) => new(stageCard.X + (stageCard.Width * 0.5f), stageCard.Y + StageFeetY);
}

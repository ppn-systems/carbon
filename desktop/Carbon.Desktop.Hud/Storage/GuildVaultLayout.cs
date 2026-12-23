// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Social;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Items.Catalog;

namespace Carbon.Desktop.Hud.Storage;

/// <summary>
/// Layout of the guild vault window (ADR-085), shared by drawing and hit testing: header, level card with progress and
/// donate buttons, two tabs, then either the 6 × 9 vault above the bag, or the log.
/// </summary>
public static class GuildVaultLayout
{
    /// <summary>Window width.</summary>
    public const float PanelW = 520f;

    /// <summary>Window height.</summary>
    public const float PanelH = 588f;

    /// <summary>Donate buttons: two fixed amounts, then what the next level still needs.</summary>
    public const int DonateButtons = 3;

    /// <summary>Log lines visible at once.</summary>
    public const int LogRows = 22;

    /// <summary>Columns of both grids.</summary>
    public const int Columns = PlayerInventoryLayout.HotbarCount;

    private const float Slot = 34f;
    private const float Gap = 4f;
    private const float VaultTop = 166f;
    private const float BagTop = 410f;
    private const float HotbarGap = 6f;

    /// <summary>Gets the window's top-left corner, centred.</summary>
    public static (float Ox, float Oy) Origin(int viewportWidth, int viewportHeight) =>
        (MathF.Floor((viewportWidth - PanelW) * 0.5f), MathF.Floor((viewportHeight - PanelH) * 0.5f));

    /// <summary>Gets the title bounds.</summary>
    public static RectangleF TitleRect(float ox, float oy) => new(ox + 20f, oy + 9f, 420f, 22f);

    /// <summary>Gets the close button.</summary>
    public static RectangleF CloseRect(float ox, float oy) => UiWindowFrame.CloseRect(new RectangleF(ox, oy, PanelW, PanelH));

    /// <summary>Gets the level card.</summary>
    public static RectangleF LevelCard(float ox, float oy) => new(ox + 16f, oy + 40f, PanelW - 32f, 88f);

    /// <summary>Gets the progress bar.</summary>
    public static RectangleF ProgressRect(float ox, float oy) => new(ox + 28f, oy + 68f, PanelW - 56f, 12f);

    /// <summary>Gets donate button <paramref name="index"/>.</summary>
    public static RectangleF DonateRect(float ox, float oy, int index) => new(ox + 28f + (index * 156f), oy + 92f, 148f, 28f);

    /// <summary>Gets tab <paramref name="index"/>: items, then log.</summary>
    public static RectangleF TabRect(float ox, float oy, int index) => new(ox + 16f + (index * 124f), oy + 134f, 118f, 24f);

    /// <summary>Gets the card the vault grid or the log sits in.</summary>
    public static RectangleF BodyCard(float ox, float oy, bool log) => new(ox + 16f, oy + VaultTop - 4f, PanelW - 32f, log ? 418f : 236f);

    /// <summary>Gets the card of the bag.</summary>
    public static RectangleF BagCard(float ox, float oy) => new(ox + 16f, oy + BagTop - 8f, PanelW - 32f, 170f);

    /// <summary>Gets vault slot <paramref name="index"/>.</summary>
    public static RectangleF VaultRect(float ox, float oy, int index) => Grid(ox, oy + VaultTop + 2f, index);

    /// <summary>Gets bag slot <paramref name="index"/> (hotbar row first).</summary>
    public static RectangleF BagRect(float ox, float oy, int index) =>
        Grid(ox, oy + BagTop + (index >= Columns ? HotbarGap : 0f), index);

    /// <summary>Gets log line <paramref name="row"/>.</summary>
    public static RectangleF LogRowRect(float ox, float oy, int row) => new(ox + 28f, oy + VaultTop + 4f + (row * 18f), PanelW - 56f, 18f);

    /// <summary>Gets whether <paramref name="point"/> is inside the window.</summary>
    public static bool Contains(Vector2 point, int viewportWidth, int viewportHeight)
    {
        (float ox, float oy) = Origin(viewportWidth, viewportHeight);
        return new RectangleF(ox, oy, PanelW, PanelH).Contains(point);
    }

    /// <summary>Finds what is under <paramref name="point"/>; <paramref name="index"/> is the slot, button or tab.</summary>
    public static GuildVaultTarget HitTest(Vector2 point, int viewportWidth, int viewportHeight, bool log, out int index)
    {
        (float ox, float oy) = Origin(viewportWidth, viewportHeight);
        index = -1;
        if (CloseRect(ox, oy).Contains(point))
        {
            return GuildVaultTarget.Close;
        }

        for (int i = 0; i < DonateButtons; i++)
        {
            if (DonateRect(ox, oy, i).Contains(point))
            {
                index = i;
                return GuildVaultTarget.Donate;
            }
        }

        for (int i = 0; i < 2; i++)
        {
            if (TabRect(ox, oy, i).Contains(point))
            {
                index = i;
                return GuildVaultTarget.Tab;
            }
        }

        if (log)
        {
            return GuildVaultTarget.None;
        }

        for (int i = 0; i < SocialLimits.MaxGuildVaultSlots; i++)
        {
            if (VaultRect(ox, oy, i).Contains(point))
            {
                index = i;
                return GuildVaultTarget.VaultSlot;
            }
        }

        for (int i = 0; i < PlayerInventoryLayout.BagLimit; i++)
        {
            if (BagRect(ox, oy, i).Contains(point))
            {
                index = i;
                return GuildVaultTarget.BagSlot;
            }
        }

        return GuildVaultTarget.None;
    }

    private static RectangleF Grid(float ox, float top, int index)
    {
        float width = (Columns * Slot) + ((Columns - 1) * Gap);
        float x0 = ox + MathF.Floor((PanelW - width) * 0.5f);
        return new RectangleF(x0 + (index % Columns * (Slot + Gap)), top + (index / Columns * (Slot + Gap)), Slot, Slot);
    }
}

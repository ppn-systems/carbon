// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Globalization;
using System.Numerics;
using Carbon.Contracts.Common;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Hud;
using Carbon.Desktop.Hud.Character;
using Carbon.Items.Enchanting;

namespace Carbon.ScreenshotTool;

/// <summary>
/// Screenshot driver for the Enchanting panel (<c>CARBON_ENCHANT_PREVIEW=&lt;count&gt;[:tooltip]</c>, ADR-052): opens the
/// forge window on its Enchant tab and sends <c>count</c> REAL Minor-scroll enchant requests for the selected item, one
/// at a time, so the server validates, spends and rolls every line exactly as in play. With <c>:tooltip</c> it then
/// closes the forge and hovers the item in the inventory. The capture waits until the last result arrived.
/// </summary>
/// <param name="session">World session.</param>
/// <param name="hud">HUD renderer.</param>
/// <param name="options">Desktop options.</param>
internal sealed class EnchantCaptureDriver(IWorldSession session, HudOverlayRenderer hud, DesktopOptions options)
{
    private const int StartFrame = 45;
    private const int FramesBetweenRequests = 50;
    private const int GiveUpFrame = 900;

    private readonly int _count = ParseCount(options?.EnchantPreview);
    private readonly bool _tooltip = options?.EnchantPreview?.EndsWith(":tooltip", StringComparison.OrdinalIgnoreCase) == true;
    private int _sent;
    private int _nextFrame = StartFrame;
    private int _doneFrame = -1;
    private int _slot = -1;
    private uint _lastSerial;

    /// <summary>Gets a value indicating whether the driver is active.</summary>
    public bool IsActive => _count > 0;

    /// <summary>Gets whether a capture should wait for the enchants (up to a safety frame).</summary>
    /// <param name="frame">Rendered frame count.</param>
    /// <returns><see langword="true"/> while requests or results are outstanding.</returns>
    public bool IsCaptureWaiting(int frame) => this.IsActive && frame < GiveUpFrame && (_doneFrame < 0 || frame < _doneFrame + (_tooltip ? 40 : 20));

    /// <summary>Gets what the driver was asked to do and has not, or <see langword="null"/>.</summary>
    public string? Failure => this.IsActive && _doneFrame < 0 ? "the enchanted item" : null;

    /// <summary>Advances the driver one frame.</summary>
    /// <param name="frame">Rendered frame count.</param>
    public void Update(int frame)
    {
        if (!this.IsActive || frame < StartFrame || _doneFrame >= 0)
        {
            return;
        }

        if (frame == StartFrame)
        {
            hud.State.Windows.CloseAll();
            hud.State.Windows.Open(hud.ForgeWindow);
            hud.ForgeWindow.EnchantMode = true;
            hud.ForgeWindow.PickEnchantScroll(0);
            _slot = hud.ForgeWindow.ResolveTargetSlot(session);
            _lastSerial = session.Forge.EnchantResultSerial;
            Console.WriteLine($"[EnchantPreview] slot {_slot.ToString(CultureInfo.InvariantCulture)}, {_count.ToString(CultureInfo.InvariantCulture)} enchant(s)");
            return;
        }

        uint serial = session.Forge.EnchantResultSerial;
        if (serial != _lastSerial)
        {
            _lastSerial = serial;
            Console.WriteLine($"[EnchantPreview] result {session.Forge.LastEnchantResult}");
            if (_sent >= _count)
            {
                _doneFrame = frame;
                return;
            }
        }

        if (_sent >= _count || frame < _nextFrame || _slot < 0)
        {
            return;
        }

        uint scroll = session.Items.Rules.Enchantments.GetScrollItemId(ScrollGrade.Minor);
        if (session.Forge.TryEnchant((ushort)_slot, EnchantAction.Enchant, (ushort)scroll, 0))
        {
            hud.ForgeWindow.BeginEnchantPending();
        }

        _sent++;
        _nextFrame = frame + FramesBetweenRequests;
    }

    /// <summary>After the enchants: the inventory hover point of the enchanted item (<c>:tooltip</c>), else <see langword="null"/>.</summary>
    /// <param name="frame">Rendered frame count.</param>
    /// <param name="width">Window width.</param>
    /// <param name="height">Window height.</param>
    /// <returns>The mouse position to pin, or <see langword="null"/>.</returns>
    public Vector2? TooltipMouse(int frame, int width, int height)
    {
        if (!_tooltip || _doneFrame < 0 || frame < _doneFrame + 10 || _slot < 0)
        {
            return null;
        }

        if (hud.ForgeWindow.IsOpen)
        {
            hud.State.Windows.Close(hud.ForgeWindow);
            hud.State.Windows.Open(hud.PlayerWindow);
            hud.PlayerWindow.ActiveTab = PlayerModalTab.Inventory;
        }

        return hud.InventoryTab.SlotCenter(_slot, width, height);
    }

    private static int ParseCount(string? spec)
    {
        if (spec is not { Length: > 0 })
        {
            return 0;
        }

        int colon = spec.IndexOf(':', StringComparison.Ordinal);
        ReadOnlySpan<char> count = colon < 0 ? spec.AsSpan() : spec.AsSpan(0, colon);
        return int.TryParse(count, NumberStyles.Integer, CultureInfo.InvariantCulture, out int n) ? Math.Clamp(n, 0, ItemEnchantments.MaxLines) : 0;
    }
}

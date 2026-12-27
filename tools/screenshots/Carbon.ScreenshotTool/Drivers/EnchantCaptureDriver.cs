// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Globalization;
using System.Numerics;
using Carbon.Contracts.Items.Forge;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Hud;
using Carbon.Desktop.Hud.Character;
using Carbon.Items.Enchanting;

namespace Carbon.ScreenshotTool.Drivers;

/// <summary>
/// Screenshot driver for the Enchanting panel (<c>CARBON_ENCHANT_PREVIEW=&lt;count&gt;[:tooltip]</c>, ADR-052): opens the
/// forge window on its Enchant tab and sends <c>count</c> REAL Minor-scroll enchant requests for the selected item, one
/// at a time, so the server validates, spends and rolls every line exactly as in play. With <c>:tooltip</c> it then
/// closes the forge and hovers the item in the inventory. The capture waits until the last result arrived.
/// </summary>
/// <param name="setup">What the drivers are built from.</param>
internal sealed class EnchantCaptureDriver(CaptureSetup setup) : CaptureDriver
{
    private const int StartFrame = 45;
    private const int FramesBetweenRequests = 50;
    private const int GiveUpFrame = 900;

    private readonly int _count = ParseCount(setup.Automation.EnchantPreview);
    private readonly IWorldSession _session = setup.Session;
    private readonly HudOverlayRenderer _hud = setup.Hud;
    private readonly bool _tooltip = setup.Automation.EnchantPreview?.EndsWith(":tooltip", StringComparison.OrdinalIgnoreCase) == true;
    private int _sent;
    private int _nextFrame = StartFrame;
    private int _doneFrame = -1;
    private int _slot = -1;
    private uint _lastSerial;

    /// <summary>Gets a value indicating whether the driver is active.</summary>
    public bool IsActive => _count > 0;

    /// <summary>Gets whether a capture should wait for the enchants (up to a safety frame).</summary>
    public override bool IsCaptureWaiting(in CaptureFrame view) =>
        this.IsActive && view.Frame < GiveUpFrame && (_doneFrame < 0 || view.Frame < _doneFrame + (_tooltip ? 40 : 20));

    /// <summary>Gets what the driver was asked to do and has not, or <see langword="null"/>.</summary>
    public override string? Failure => this.IsActive && _doneFrame < 0 ? "the enchanted item" : null;

    /// <summary>Advances the driver one frame.</summary>
    public override void Update(int frame)
    {
        if (!this.IsActive || frame < StartFrame || _doneFrame >= 0)
        {
            return;
        }

        if (frame == StartFrame)
        {
            _hud.State.Windows.CloseAll();
            _hud.State.Windows.Open(_hud.ForgeWindow);
            _hud.ForgeWindow.EnchantMode = true;
            _hud.ForgeWindow.PickEnchantScroll(0);
            _slot = _hud.ForgeWindow.ResolveTargetSlot(_session);
            _lastSerial = _session.Forge.EnchantResultSerial;
            Console.WriteLine($"[EnchantPreview] slot {_slot.ToString(CultureInfo.InvariantCulture)}, {_count.ToString(CultureInfo.InvariantCulture)} enchant(s)");
            return;
        }

        uint serial = _session.Forge.EnchantResultSerial;
        if (serial != _lastSerial)
        {
            _lastSerial = serial;
            Console.WriteLine($"[EnchantPreview] result {_session.Forge.LastEnchantResult}");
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

        uint scroll = _session.Items.Rules.Enchantments.GetScrollItemId(ScrollGrade.Minor);
        if (_session.Forge.TryEnchant((ushort)_slot, EnchantAction.Enchant, (ushort)scroll, 0))
        {
            _hud.ForgeWindow.BeginEnchantPending();
        }

        _sent++;
        _nextFrame = frame + FramesBetweenRequests;
    }

    /// <summary>After the enchants: the inventory hover point of the enchanted item (<c>:tooltip</c>), else <see langword="null"/>.</summary>
    public override Vector2? Mouse(int frame, int width, int height)
    {
        if (!_tooltip || _doneFrame < 0 || frame < _doneFrame + 10 || _slot < 0)
        {
            return null;
        }

        if (_hud.ForgeWindow.IsOpen)
        {
            _hud.State.Windows.Close(_hud.ForgeWindow);
            _hud.State.Windows.Open(_hud.PlayerWindow);
            _hud.PlayerWindow.ActiveTab = PlayerModalTab.Inventory;
        }

        return _hud.InventoryTab.SlotCenter(_slot, width, height);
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

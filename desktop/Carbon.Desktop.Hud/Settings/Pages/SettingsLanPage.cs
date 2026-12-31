// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Hud;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Localization.Text;
using Carbon.Desktop.Abstractions.Singleplayer.Lan;
using Carbon.Desktop.Hud.Activities.Rift;
using Carbon.Desktop.Hud.Common;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.Ui.Skin.Elements;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Primitives.Net;

namespace Carbon.Desktop.Hud.Settings.Pages;

/// <summary>
/// The door of a local world (ADR-203 D6, D7): whether it is open, where friends reach it, who is in, and the ways to send
/// one out or to close it.
/// </summary>
/// <param name="clock">Times the question before a guest is sent out, and how long the answer to a copy shows.</param>
internal sealed class SettingsLanPage(Func<double> clock) : SettingsPageView
{
    private const double CopiedSeconds = 2.0;

    private readonly AskFirst<string> _sendOut = new(LeaveConfirm.MaxSeconds);
    private readonly CachedText _countText = new();
    private readonly string[] _addressLines = new string[SettingsLanLayout.AddressRows];
    private LanStatus? _linesOf;
    private int _copiedRow = -1;
    private double _copiedAt;
    private bool _copyFailed;

    public override SettingsPage Id => SettingsPage.Lan;

    public override string HeadingKey => "settings.lan_title";

    /// <summary>Gets the guest a press on "Remove" was confirmed for.</summary>
    public string Chosen { get; private set; } = string.Empty;

    private LanStatus Door => this.Context.Lan ?? LanStatus.Closed;

    private int AddressCount => Math.Min(this.Door.Addresses.Count, SettingsLanLayout.AddressRows);

    private int GuestCount => Math.Min(this.Door.Guests.Count, SettingsLanLayout.GuestRows);

    public override void Enter()
    {
        _copiedRow = -1;
        _sendOut.Reset();
    }

    public override void CollectStops(HudFocusTargets targets, float ox, float oy)
    {
        for (int row = 0; this.Context.CopyText is not null && row < this.AddressCount; row++)
        {
            targets.Add(SettingsLanLayout.Copy(ox, oy, row));
        }

        for (int i = 0; i < this.GuestCount; i++)
        {
            targets.Add(SettingsLanLayout.SendOut(ox, oy, this.AddressCount, i));
        }

        targets.Add(SettingsLanLayout.Close(ox, oy));
    }

    public override SettingsModalAction Click(Vector2 point, float ox, float oy)
    {
        LanStatus door = this.Door;
        for (int row = 0; row < this.AddressCount; row++)
        {
            if (this.Context.CopyText is { } copy && SettingsLanLayout.Copy(ox, oy, row).Contains(point))
            {
                _copyFailed = !copy(Endpoint(door, row));
                (_copiedRow, _copiedAt) = (row, clock());
                return SettingsModalAction.None;
            }
        }

        for (int i = 0; i < this.GuestCount; i++)
        {
            if (SettingsLanLayout.SendOut(ox, oy, this.AddressCount, i).Contains(point))
            {
                if (!_sendOut.Press(door.Guests[i], clock()))
                {
                    return SettingsModalAction.None;
                }

                this.Chosen = door.Guests[i];
                return SettingsModalAction.SendOutGuest;
            }
        }

        return SettingsLanLayout.Close(ox, oy).Contains(point) && door.State is LanDoorState.Open or LanDoorState.Opening
            ? SettingsModalAction.CloseLan
            : SettingsModalAction.None;
    }

    public override void DrawSkin(in SettingsSkinPass pass, float ox, float oy)
    {
        for (int row = 0; row < this.AddressCount; row++)
        {
            RectangleF line = SettingsLanLayout.Address(ox, oy, row);
            UiButton.Draw(pass.SpriteBatch, pass.Skin, in line, UiButtonKind.Secondary, UiButtonState.Normal);
            if (this.Context.CopyText is not null)
            {
                RectangleF copy = SettingsLanLayout.Copy(ox, oy, row);
                UiButton.Draw(pass.SpriteBatch, pass.Skin, in copy, UiButtonKind.Primary, UiButton.Resolve(in copy, pass.Mouse, pointerDown: false));
            }
        }

        for (int i = 0; i < this.GuestCount; i++)
        {
            RectangleF button = SettingsLanLayout.SendOut(ox, oy, this.AddressCount, i);
            UiButtonKind kind = this.IsAsked(this.Door.Guests[i]) ? UiButtonKind.Danger : UiButtonKind.Secondary;
            UiButton.Draw(pass.SpriteBatch, pass.Skin, in button, kind, UiButton.Resolve(in button, pass.Mouse, pointerDown: false));
        }

        RectangleF close = SettingsLanLayout.Close(ox, oy);
        UiButton.Draw(pass.SpriteBatch, pass.Skin, in close, UiButtonKind.Danger, UiButton.Resolve(in close, pass.Mouse, pointerDown: false));
    }

    public override void DrawText(SpriteBatch spriteBatch, BitmapFont font, float ox, float oy)
    {
        LanStatus door = this.Door;
        this.Line(spriteBatch, font, this.StatusText(door), SettingsLanLayout.Status(ox, oy), UiPalette.TextWarm);
        string heading = door.Addresses.Count > 0 || door.State != LanDoorState.Open ? "settings.lan_addresses" : "settings.lan_no_address";
        this.Line(spriteBatch, font, GameText.Get(heading), SettingsLanLayout.AddressHeading(ox, oy), UiPalette.TextMuted);
        this.DrawAddresses(spriteBatch, font, door, ox, oy);
        this.Line(spriteBatch, font, GameText.Get("settings.lan_how"), SettingsLanLayout.Hint(ox, oy, this.AddressCount, 0), UiPalette.TextMuted);
        this.Line(
            spriteBatch, font, GameText.Get("settings.lan_firewall"), SettingsLanLayout.Hint(ox, oy, this.AddressCount, 1), UiPalette.TextMuted);
        this.Line(
            spriteBatch, font, GameText.Get(door.Guests.Count == 0 ? "settings.lan_no_guests" : "settings.lan_guests"),
            SettingsLanLayout.GuestHeading(ox, oy, this.AddressCount), UiPalette.TextMuted);
        for (int i = 0; i < this.GuestCount; i++)
        {
            RectangleF guest = SettingsLanLayout.Guest(ox, oy, this.AddressCount, i);
            RectangleF name = new(guest.X, guest.Y, SettingsLanLayout.SendOut(ox, oy, this.AddressCount, i).X - guest.X - 8f, guest.Height);
            this.Line(spriteBatch, font, door.Guests[i], name, UiPalette.TextPrimary);
            RectangleF button = SettingsLanLayout.SendOut(ox, oy, this.AddressCount, i);
            string label = this.IsAsked(door.Guests[i]) ? "settings.lan_send_out_confirm" : "settings.lan_send_out";
            this.Line(spriteBatch, font, GameText.Get(label), button, UiPalette.TextPrimary);
        }

        this.Line(spriteBatch, font, GameText.Get("settings.lan_close"), SettingsLanLayout.Close(ox, oy), UiPalette.TextPrimary);
    }

    private string CopyKey(int row)
    {
        if (row != _copiedRow || clock() - _copiedAt >= CopiedSeconds)
        {
            return "settings.lan_copy";
        }

        return _copyFailed ? "settings.lan_copy_failed" : "settings.lan_copied";
    }

    private bool IsAsked(string guest) => _sendOut.IsAsking(clock()) && _sendOut.WasAskedAbout(guest);

    private static string Endpoint(LanStatus door, int row) => $"{door.Addresses[row].Host}:{door.Port}";

    private static string Network(AddressOrigin origin) => GameText.Get(origin switch
    {
        AddressOrigin.Tailscale => "settings.lan_network_tailscale",
        AddressOrigin.Radmin => "settings.lan_network_radmin",
        AddressOrigin.Hamachi => "settings.lan_network_hamachi",
        AddressOrigin.Unreadable or AddressOrigin.ThisMachine or AddressOrigin.LocalNetwork or AddressOrigin.Elsewhere or _ =>
            "settings.lan_network_home",
    });

    private void DrawAddresses(SpriteBatch spriteBatch, BitmapFont font, LanStatus door, float ox, float oy)
    {
        // Built once for a status, which never changes once made.
        if (!ReferenceEquals(_linesOf, door))
        {
            _linesOf = door;
            _copiedRow = -1;
            for (int row = 0; row < this.AddressCount; row++)
            {
                _addressLines[row] = $"{Network(door.Addresses[row].Origin)}    {Endpoint(door, row)}";
            }
        }

        for (int row = 0; row < this.AddressCount; row++)
        {
            RectangleF line = SettingsLanLayout.Address(ox, oy, row);
            RectangleF copy = SettingsLanLayout.Copy(ox, oy, row);
            RectangleF words = this.Context.CopyText is null ? line : new RectangleF(line.X, line.Y, copy.X - line.X, line.Height);
            this.Line(spriteBatch, font, _addressLines[row], words, UiPalette.TextPrimary);
            if (this.Context.CopyText is not null)
            {
                this.Line(spriteBatch, font, GameText.Get(this.CopyKey(row)), copy, UiPalette.TextPrimary);
            }
        }
    }

    private string StatusText(LanStatus door) => door.State switch
    {
        LanDoorState.Open => _countText.Format("settings.lan_status_open", new TextArg("count", door.Guests.Count + 1)),
        LanDoorState.Opening => GameText.Get("settings.lan_status_opening"),
        LanDoorState.Closing => GameText.Get("settings.lan_status_closing"),
        LanDoorState.Closed or _ => GameText.Get("settings.lan_status_closed"),
    };

    private void Line(SpriteBatch spriteBatch, BitmapFont font, string text, RectangleF rect, ColorRgba color) =>
        UiText.DrawCenteredTruncatedText(spriteBatch, font, text, in rect, rect.Width - 12f, color, UiPalette.TextOutline, 1f);
}

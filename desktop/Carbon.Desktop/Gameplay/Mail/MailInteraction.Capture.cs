// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Ui.Controls;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Contracts.Entities;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Mail;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Gameplay.Interaction;
using Carbon.Desktop.Hud.Mail;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;

namespace Carbon.Desktop.Gameplay.Mail;

// Screenshot automation (CARBON_MAIL): real requests only.
internal sealed partial class MailInteraction
{
    private bool _autoDone;
    private int _autoNextFrame = 60;
    private int _autoSettled;

    /// <summary>Gets whether a screenshot should wait for what the <c>CARBON_MAIL</c> mode shows.</summary>
    /// <param name="frame">The scene's frame count.</param>
    public bool IsCaptureWaiting(int frame) => options?.MailAuto is "inbox" or "write" or "claim" && frame < 2400 && _autoSettled < 30;

    /// <summary>
    /// Gets whether what <paramref name="mode"/> names is in the mail <paramref name="window"/>: the window (<c>write</c>),
    /// an open letter (<c>inbox</c>), or an open letter with nothing left to claim (<c>claim</c>). Other modes name nothing.
    /// </summary>
    internal static bool IsSceneShown(string? mode, MailContents? window, MailViewState view) => mode switch
    {
        "write" => window is not null,
        "inbox" or "claim" => window is not null && MailLabels.Opened(window, view) is { } letter && (mode == "inbox" || !letter.HasContents),
        _ => true,
    };

    /// <summary>Takes the next step of the <c>CARBON_MAIL</c> mode.</summary>
    /// <param name="frame">The scene's frame count.</param>
    public void Automate(int frame)
    {
        string? mode = options?.MailAuto;
        if (mode is null || !_session.IsReady)
        {
            return;
        }

        MailContents? active = _session.Mail.Active;
        if (_autoDone)
        {
            _autoSettled = IsSceneShown(mode, active, this.View) ? _autoSettled + 1 : 0;
            return;
        }

        if (frame < _autoNextFrame)
        {
            return;
        }

        _autoNextFrame = frame + 60;
        if (!this.TryFindNearestPlayerName(out string name))
        {
            return;
        }

        // The inbox modes wait for the letter before they open the window.
        if (mode is "inbox" or "claim" && _session.Mail.Unread == 0 && active is null)
        {
            _ = _session.Mail.TryPoll();
            return;
        }

        if (active is null)
        {
            _ = _session.Mail.TryOpen();
            return;
        }

        switch (mode)
        {
            case "send":
                this.Fill(name);
                this.Post();
                _autoDone = true;
                break;
            case "write":
                this.Fill(name);
                this.View.Tab = MailTab.Write;
                this.View.ConfirmSend = true;
                _autoDone = true;
                break;
            case "inbox" or "claim" when active.Letters.Count > 0:
                this.View.Selected = active.Letters[0].Id;
                _ = mode == "claim" ? _session.Mail.TryClaim(this.View.Selected) : _session.Mail.TryRead(this.View.Selected);
                _autoDone = true;
                break;
            default:
                break;
        }

        this.View.Touch();
    }

    // Two bag stacks, some gold and a Vietnamese message.
    private void Fill(string recipient)
    {
        this.View.ClearLetter();
        Type(this.View.Recipient, recipient);
        Type(this.View.Message, GameText.Get("mail.sample"));
        Type(this.View.Gold, "500");
        for (int i = 0, attached = 0; i < PlayerInventoryLayout.BagLimit && attached < 2; i++)
        {
            ItemSlot item = BagSlots.Read(_session, i);
            if (!item.IsEmpty)
            {
                this.View.Toggle(i, in item);
                attached++;
            }
        }
    }

    // A box takes characters only while it has the keyboard.
    private static void Type(TextFieldBuffer box, string text)
    {
        box.IsFocused = true;
        foreach (char ch in text)
        {
            _ = box.AppendChar(ch);
        }

        box.IsFocused = false;
    }

    private bool TryFindNearestPlayerName(out string name)
    {
        name = string.Empty;
        float best = float.MaxValue;
        Vector2 me = _session.LocalPlayerInterpolatedPosition;
        IReadOnlyList<RemoteEntityView> remotes = _session.RemoteEntities;
        for (int i = 0; i < remotes.Count; i++)
        {
            float d = Vector2.DistanceSquared(me, remotes[i].Position);
            if (remotes[i].Kind == EntityKind.Player && d < best)
            {
                best = d;
                name = remotes[i].Name;
            }
        }

        return !string.IsNullOrEmpty(name);
    }
}

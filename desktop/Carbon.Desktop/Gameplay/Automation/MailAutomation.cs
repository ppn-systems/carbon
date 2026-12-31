// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Numerics;
using Carbon.Contracts.Entities.Presence;
using Carbon.Desktop.Abstractions.Configuration.Launch;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Mail;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Abstractions.World.Views;
using Carbon.Desktop.Hud.Inventory.Bags;
using Carbon.Desktop.Hud.Social.Mail;
using Carbon.Desktop.Hud.Windows.Menus;
using Carbon.Desktop.Ui.Controls.Text;
using Carbon.Items.Containers;

namespace Carbon.Desktop.Gameplay.Automation;

/// <summary>The screenshot tool's <c>CARBON_MAIL</c> modes: real requests only.</summary>
/// <param name="terrain">Who stands near, and whether the hero is in the world.</param>
/// <param name="inventory">The bag a letter is filled from.</param>
/// <param name="mail">The mail.</param>
/// <param name="window">The mail window.</param>
/// <param name="options">What the client does by itself.</param>
internal sealed class MailAutomation(IWorldTerrainView terrain, IWorldInventoryView inventory, IMailSession mail, MailWindow window, AutomationOptions options)
{
    private bool _autoDone;
    private int _autoNextFrame = 60;
    private int _autoSettled;

    /// <summary>Gets whether a screenshot should wait for what the <c>CARBON_MAIL</c> mode shows.</summary>
    /// <param name="frame">The scene's frame count.</param>
    public bool IsCaptureWaiting(int frame) => options.MailAuto is "inbox" or "write" or "claim" && frame < 2400 && _autoSettled < 30;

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
        string? mode = options.MailAuto;
        if (mode is null || !terrain.IsReady)
        {
            return;
        }

        MailContents? active = mail.Active;
        if (_autoDone)
        {
            _autoSettled = IsSceneShown(mode, active, window.View) ? _autoSettled + 1 : 0;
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
        if (mode is "inbox" or "claim" && mail.Unread == 0 && active is null)
        {
            _ = mail.TryPoll();
            return;
        }

        if (active is null)
        {
            _ = mail.TryOpen();
            return;
        }

        switch (mode)
        {
            case "send":
                this.Fill(name);
                _ = mail.TrySend(LetterDraft.Of(window.View, inventory));
                _autoDone = true;
                break;
            case "write":
                this.Fill(name);
                window.View.Tab = MailTab.Write;
                window.View.ConfirmSend = true;
                _autoDone = true;
                break;
            case "inbox" or "claim" when active.Letters.Count > 0:
                window.View.Selected = active.Letters[0].Id;
                _ = mode == "claim" ? mail.TryClaim(window.View.Selected) : mail.TryRead(window.View.Selected);
                _autoDone = true;
                break;
            default:
                break;
        }

        window.View.Touch();
    }

    // Two bag stacks, some gold and a Vietnamese message.
    private void Fill(string recipient)
    {
        window.View.ClearLetter();
        Type(window.View.Recipient, recipient);
        Type(window.View.Message, GameText.Get("mail.sample"));
        Type(window.View.Gold, "500");
        for (int i = 0, attached = 0; i < PlayerInventoryLayout.BagLimit && attached < 2; i++)
        {
            ItemSlot item = BagSlots.Read(inventory, i);
            if (!item.IsEmpty)
            {
                window.View.Toggle(i, in item);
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
        Vector2 me = terrain.LocalPlayerInterpolatedPosition;
        IReadOnlyList<RemoteEntityView> remotes = terrain.RemoteEntities;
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

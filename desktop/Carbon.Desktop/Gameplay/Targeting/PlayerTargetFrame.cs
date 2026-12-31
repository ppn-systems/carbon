// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Numerics;
using Carbon.Contracts.Entities.Presence;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Social;
using Carbon.Desktop.Abstractions.World.Economy;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Abstractions.World.Social;
using Carbon.Desktop.Abstractions.World.Views;
using Carbon.Desktop.Gameplay.Interaction;
using Carbon.Desktop.Hud.Composition;
using Carbon.Desktop.Hud.Economy.PlayerTrade;
using Carbon.Desktop.Hud.Elements;
using Carbon.Desktop.Hud.Status.Targeting;
using Carbon.Desktop.Input;

namespace Carbon.Desktop.Gameplay.Targeting;

/// <summary>
/// The frame of the targeted player: its icons (trade, whisper, friend, guild, duel, party), the list of the others, and
/// the targets that left view.
/// </summary>
/// <param name="terrain">Who stands near.</param>
/// <param name="duels">The duels.</param>
/// <param name="parties">The party.</param>
/// <param name="trade">Trade between players.</param>
/// <param name="social">Friends and guild.</param>
/// <param name="hud">HUD that draws the frame.</param>
internal sealed class PlayerTargetFrame(IWorldTerrainView terrain, IDuelSession duels, IPartySession parties, IPlayerTradeSession trade, ISocialSession social, HudOverlayRenderer hud)
{
    private readonly RemoteEntityView[] _targets = new RemoteEntityView[PlayerTargetWidget.MaxTargets];

    /// <summary>Handles a click on the frame.</summary>
    /// <returns><see langword="true"/> when the click was used here.</returns>
    public bool HandleClick(in DesktopInputFrame input, int width, int height)
    {
        if (!input.LeftClickPressed)
        {
            return false;
        }

        (Vector2 mouse, _, _) = CanvasPointer.Of(hud, input.MouseScreenPosition, width, height);
        HudUiState state = hud.State;
        int count = PlayerTargetWidget.Resolve(terrain, state.PlayerTargets, _targets);
        if (count == 0)
        {
            return false;
        }

        float top = hud.Surface.LeftColumn.TargetTop;
        for (int i = 0; i < PlayerTargetWidget.Icons.Length; i++)
        {
            if (PlayerTargetWidget.IconRect(i, top).Contains(mouse))
            {
                this.Press(i);
                return true;
            }
        }

        for (int i = 1; i < count; i++)
        {
            if (PlayerTargetWidget.RowRect(i - 1, top).Contains(mouse))
            {
                state.FocusPlayerTarget(_targets[i].NetworkId);
                return true;
            }
        }

        if (PlayerTargetWidget.CardRect(top).Contains(mouse))
        {
            state.CyclePlayerTarget();
            return true;
        }

        return false;
    }

    /// <summary>Drops targets that left view, once a frame (they are listed again when clicked).</summary>
    public void Prune()
    {
        List<ulong> targets = hud.State.PlayerTargets;
        if (targets.Count == 0)
        {
            return;
        }

        IReadOnlyList<RemoteEntityView> remotes = terrain.RemoteEntities;
        for (int t = targets.Count - 1; t >= 0; t--)
        {
            bool seen = false;
            for (int i = 0; i < remotes.Count && !seen; i++)
            {
                seen = remotes[i].NetworkId == targets[t] && remotes[i].Kind == EntityKind.Player;
            }

            if (!seen)
            {
                targets.RemoveAt(t);
            }
        }
    }

    // The first icon asks for a trade, which needs no name and no leave of the server's; the others act by name (ADR-060).
    private void Press(int icon)
    {
        PlayerTradeGlyph glyph = PlayerTargetWidget.Icons[icon];
        RemoteEntityView target = _targets[0];
        if (glyph == PlayerTradeGlyph.Trade)
        {
            if (trade.TryRequest(target.NetworkId))
            {
                hud.Toasts.Push(GameText.Get("player_trade.request_sent"));
            }

            return;
        }

        string name = target.Name ?? string.Empty;
        if (name.Length == 0 || !PlayerTargetWidget.IsEnabled(hud.State.PlayerTargetActions, icon))
        {
            return;
        }

        if (glyph == PlayerTradeGlyph.Whisper)
        {
            hud.State.Chat.BeginWhisper(name);
        }
        else if (glyph == PlayerTradeGlyph.Friend)
        {
            _ = social.FriendRequests.TryRequest(name);
        }
        else if (glyph == PlayerTradeGlyph.Guild)
        {
            _ = social.GuildRequests.TryInvite(name);
        }
        else if (glyph == PlayerTradeGlyph.Party)
        {
            _ = parties.TryInvite(name);
        }
        else if (glyph == PlayerTradeGlyph.Duel && duels.TryInvite(target.NetworkId))
        {
            hud.Toasts.Push(GameText.Get("duel.invite_sent"));
        }
    }
}

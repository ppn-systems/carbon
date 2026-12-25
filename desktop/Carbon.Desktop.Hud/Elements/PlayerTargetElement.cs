// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using System;
using Carbon.Graphics.Batching.Common;
using Carbon.Contracts.Social;
using Carbon.Desktop.Abstractions.Social;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Abstractions.World.Parties;
using Carbon.Desktop.Hud.Targeting;
using Carbon.Graphics.Batching.Sprites;

namespace Carbon.Desktop.Hud.Elements;

/// <summary>The player target frame at the top left (ADR-059), and which of its icons the local player can use (ADR-060).</summary>
internal sealed class PlayerTargetElement(HudSurface surface) : HudElementView
{
    private readonly RemoteEntityView[] _targets = new RemoteEntityView[PlayerTargetWidget.MaxTargets];
    private int _count;

    internal override HudElement Element => HudElement.PlayerTargetFrame;

    /// <summary>Gets how many targeted players are in view.</summary>
    public int Count => _count;

    internal override void Prepare(in HudStep step) => _count = PlayerTargetWidget.Resolve(step.World, surface.State.PlayerTargets, _targets);

    internal override PlateKind HitPlate(IWorldReadModel world, Vector2 mouse, int windowWidth, int windowHeight)
    {
        (Vector2 point, _) = surface.ToCanvas(mouse, windowWidth);
        if (surface.State.IsSingleplayer || _count == 0)
        {
            return PlateKind.None;
        }

        RectangleF card = PlayerTargetWidget.CardRect(surface.LeftColumn.TargetTop);
        return new RectangleF(card.X, card.Y, card.Width, PlayerTargetWidget.HeightOf(_count)).Contains(point) ? PlateKind.Plate : PlateKind.None;
    }

    /// <summary>Enables the icons the latest friends, guild and party allow on the focused player.</summary>
    public void UpdateActions(ISocialSession social)
    {
        SocialSnapshot snapshot = social.Snapshot;
        surface.State.PlayerTargetActions = _count > 0
            ? Actions(snapshot, _targets[0].Name ?? string.Empty, social.GetGuildTag(_targets[0].Name ?? string.Empty)) |
              PartyActionBit(surface.State.Party, _targets[0].Name ?? string.Empty)
            : PlayerTargetWidget.TradeOnly;
    }

    /// <summary>
    /// Gets the player target frame icons the local player can use on <paramref name="targetName"/> (ADR-060): Trade, Duel and
    /// Whisper always, Add friend when not a friend yet, Invite to guild when the local rank may invite and the target is
    /// in no guild.
    /// </summary>
    /// <param name="snapshot">The local player's friends and guild.</param>
    /// <param name="targetName">The focused player.</param>
    /// <param name="targetTag">The focused player's guild tag (empty when in no guild).</param>
    /// <returns>Bit <c>i</c> enables <see cref="PlayerTargetWidget.Icons"/>[i].</returns>
    internal static int Actions(SocialSnapshot snapshot, string targetName, string targetTag)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        int mask = 0b1_0011;
        if (targetName.Length > 0 && !snapshot.IsFriend(targetName))
        {
            mask |= 0b0100;
        }

        bool member = false;
        for (int i = 0; i < snapshot.Members.Count; i++)
        {
            member |= string.Equals(snapshot.Members[i].Name, targetName, StringComparison.OrdinalIgnoreCase);
        }

        if (targetName.Length > 0 && snapshot.MyRank >= GuildRank.Officer && !member && targetTag.Length == 0)
        {
            mask |= 0b1000;
        }

        return mask;
    }

    /// <summary>The target frame's party invite bit: set when the local player may invite the target.</summary>
    internal static int PartyActionBit(PartyView? party, string targetName)
    {
        if (targetName.Length == 0 || (party is not null && (!party.IsLeader || party.Members.Count >= SocialLimits.MaxPartyMembers)))
        {
            return 0;
        }

        for (int i = 0; party is not null && i < party.Members.Count; i++)
        {
            if (string.Equals(party.Members[i].Name, targetName, StringComparison.OrdinalIgnoreCase))
            {
                return 0;
            }
        }

        return 1 << PlayerTargetWidget.PartyIcon;
    }

    internal override void DrawSkin(SpriteBatch spriteBatch, in HudFrame f)
    {
        if (!surface.State.IsSingleplayer)
        {
            PlayerTargetWidget.DrawSkin(spriteBatch, f.Skin, _targets.AsSpan(0, _count), surface.LeftColumn.TargetTop, f.BackgroundMouse, surface.State.PlayerTargetActions);
        }
    }

    internal override void DrawGeometry(in HudFrame f)
    {
        if (!surface.State.IsSingleplayer)
        {
            PlayerTargetWidget.DrawGeometry(f.Geometry, _targets.AsSpan(0, _count), surface.LeftColumn.TargetTop, surface.State.PlayerTargetActions);
        }
    }

    internal override void DrawText(SpriteBatch spriteBatch, in HudFrame f)
    {
        if (!surface.State.IsSingleplayer)
        {
            PlayerTargetWidget.DrawText(spriteBatch, f.Skin, f.Fonts.Ui, _targets.AsSpan(0, _count), surface.LeftColumn.TargetTop, f.BackgroundMouse, surface.State.PlayerTargetActions, f.World.Progression?.Current, surface.Settings.Display.ShowRealmTitles, f.World.GetPlayerTitle(_targets[0].Name ?? string.Empty));
        }
    }
}

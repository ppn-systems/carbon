// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Entities;
using Carbon.Contracts.Entities.S2C;
using Carbon.Contracts.Items.S2C;
using Carbon.Contracts.Social;
using Carbon.Contracts.Social.S2C;
using Carbon.Desktop.Abstractions.Chat;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Hud;
using Carbon.Desktop.Networking.Duels;
using Carbon.Desktop.Networking.GuildWars;
using Carbon.Desktop.Networking.PlayerTrade;

namespace Carbon.ScreenshotTool;

/// <summary>
/// <c>CARBON_UI_PREVIEW=invite-cards|war-flags|duel-outside</c>: states of prompt 257 that one client cannot bring about by
/// itself. Pushed into the client's sessions as the server would; the server is told nothing.
/// </summary>
internal sealed class DuelPreview
{
    public const string ThreeCards = "invite-cards";
    public const string WarFlags = "war-flags";
    public const string OutsideRing = "duel-outside";

    private const float RingRadius = 384f;

    private bool _done;
    private long _nextMs;

    /// <summary>Applies <paramref name="preview"/> when it is one of this class's; returns whether it was.</summary>
    public bool Apply(HudOverlayRenderer hud, IWorldSession session, string preview)
    {
        switch (preview)
        {
            case ThreeCards:
                this.OfferTradeAndParty(hud, session);
                return true;
            case WarFlags:
                this.HoldWar(session);
                return true;
            case OutsideRing:
                this.StepOutside(session);
                return true;
            default:
                return false;
        }
    }

    // Beside the companion's real duel invitation: a trade request and a party invitation with a long name.
    private void OfferTradeAndParty(HudOverlayRenderer hud, IWorldSession session)
    {
        if (_done || !session.IsReady || session.PlayerTrade is not PlayerTradeSession trade)
        {
            return;
        }

        _done = true;
        using PlayerTradeInvite invite = new() { RequesterNetworkId = 900_001UL, RequesterName = "Ngọc Lan", ExpiresInSeconds = 18 };
        trade.OnInvite(invite);
        hud.State.Chat.Add(new ChatLine
        {
            Channel = ChatChannel.System,
            NoticeKind = SystemNoticeKind.PartyInvite,
            Args = ["Maximilian_the_Longest"],
            Text = "Maximilian_the_Longest",
            NoticeId = 900_002U,
            ExpiresAt = DateTimeOffset.UtcNow.AddSeconds(50),
        });
    }

    // A war on the first arena with one flag of each holder.
    private void HoldWar(IWorldSession session)
    {
        if (_done || !session.IsReady || session.GuildWars is not GuildWarSession wars)
        {
            return;
        }

        _done = true;
        using GuildWarStatus status = new()
        {
            Phase = GuildWarPhase.Fighting,
            SignedUp = true,
            OpponentName = "Hắc Long",
            OpponentTag = "HL",
            OwnScore = 120,
            EnemyScore = 95,
            CentreFlag = GuildWarFlagOwner.Own,
            NorthFlag = GuildWarFlagOwner.Enemy,
            SouthFlag = GuildWarFlagOwner.Neutral,
            TimeLeftMs = 600_000U,
        };
        wars.OnStatus(status);
    }

    // A fight against the player in view, with the local player a little past the ring's east side.
    private void StepOutside(IWorldSession session)
    {
        long now = Environment.TickCount64;
        if (now < _nextMs || !session.IsReady || session.Duels is not DuelSession duels)
        {
            return;
        }

        foreach (RemoteEntityView remote in session.RemoteEntities)
        {
            if (remote.Kind != EntityKind.Player)
            {
                continue;
            }

            _nextMs = now + 2000L;
            Vector2 centre = session.LocalPlayerInterpolatedPosition - new Vector2(RingRadius + 24f, 0f);
            using DuelStatus status = new()
            {
                Phase = DuelPhase.Fighting,
                OpponentNetworkId = remote.NetworkId,
                CenterX = centre.X,
                CenterY = centre.Y,
                Radius = RingRadius,
                TimeLeftMs = 150_000U,
                ReturnMs = 4_000U,
            };
            duels.OnStatus(status);
            return;
        }
    }
}

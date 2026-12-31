// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Contracts.Social.Guilds;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Social;
using Carbon.Desktop.Hud.Common;
using Carbon.Desktop.Hud.Social.Tabs;
using Carbon.Desktop.Ui.Fonts;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.Ui.Skin.Elements;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;

namespace Carbon.Desktop.Hud.Social.Guild;

/// <summary>The chosen member: who they are and what may be done with them; for oneself, what one's rank may do.</summary>
/// <param name="roster">Who is chosen.</param>
internal sealed class GuildChosenMemberCard(GuildRoster roster)
{
    private const float NameTop = 8f;
    private const float MetaTop = 30f;
    public const float PresenceTop = 46f;
    private const float RightsTop = 66f;

    private readonly CachedLabel<(GuildRank Rank, ulong Power, byte ClassId, int Version)> _meta = new();
    private readonly CachedLabel<(long Bucket, int Version)> _seen = new();

    public bool Press(in SocialFrame frame, in GuildLayout layout, Vector2 mouse)
    {
        if (!this.TryGet(in frame, in layout, out GuildMemberEntry chosen, out ChosenMemberActions actions))
        {
            return false;
        }

        if (actions.Whisper.Contains(mouse))
        {
            frame.Chat.BeginWhisper(chosen.Name);
            frame.State.Dismiss();
        }
        else if (actions.Party.Contains(mouse))
        {
            frame.State.PendingPartyInvite = chosen.Name;
        }
        else if (actions.Rank.Contains(mouse))
        {
            _ = actions.Promotes
                ? frame.Social.MembershipRequests.TryPromote(chosen.Name)
                : frame.Social.MembershipRequests.TryDemote(chosen.Name);
        }
        else if (actions.Transfer.Contains(mouse))
        {
            frame.State.OpenConfirm(SocialConfirmKind.TransferLeader, chosen.Name);
        }
        else if (actions.Kick.Contains(mouse))
        {
            frame.State.OpenConfirm(SocialConfirmKind.KickMember, chosen.Name);
        }
        else
        {
            return false;
        }

        return true;
    }

    public void DrawSkin(SpriteBatch spriteBatch, NineSliceUiSkin skin, in SocialFrame frame, in GuildLayout layout)
    {
        UiSurface.DrawCard(spriteBatch, skin, layout.MemberCard);
        if (!this.TryGet(in frame, in layout, out _, out ChosenMemberActions actions))
        {
            return;
        }

        Face(spriteBatch, skin, actions.Whisper, UiButtonKind.Secondary, frame.Pointer);
        Face(spriteBatch, skin, actions.Rank, UiButtonKind.Secondary, frame.Pointer);
        Face(spriteBatch, skin, actions.Party, UiButtonKind.Secondary, frame.Pointer);
        Face(spriteBatch, skin, actions.Transfer, UiButtonKind.Secondary, frame.Pointer);
        Face(spriteBatch, skin, actions.Kick, UiButtonKind.Danger, frame.Pointer);
    }

    public void DrawText(SpriteBatch spriteBatch, GameFontSet fonts, in SocialFrame frame, in GuildLayout layout)
    {
        RectangleF card = layout.MemberCard;
        if (!this.TryGet(in frame, in layout, out GuildMemberEntry chosen, out ChosenMemberActions actions))
        {
            SocialControls.Hint(spriteBatch, fonts.Ui, GameText.Get("social.guild.select_member_hint"), card);
            return;
        }

        int version = GameText.Current.Version;
        float x = card.X + UiMetrics.CardInset;
        float width = card.Width - (UiMetrics.CardInset * 2f);
        SocialControls.Line(spriteBatch, fonts.Ui, chosen.Name, x, card.Y + NameTop, width, UiPalette.TextPrimary, UiMetrics.TitleScale);
        string meta = _meta.Get(
            (chosen.Rank, chosen.Power, chosen.ClassId, version),
            static k => $"{SocialTimeFormatter.RankName(k.Rank)} · {SocialTimeFormatter.LevelAndClass(k.Power, k.ClassId)}");
        SocialControls.Line(spriteBatch, fonts.Ui, meta, x, card.Y + MetaTop, width, UiPalette.TextPrimary, UiMetrics.CaptionScale);
        string seen = chosen.Online
            ? GameText.Get("social.online")
            : _seen.Get(
                (SocialTimeFormatter.LastOnlineBucket(chosen.LastOnlineUnixSeconds, frame.NowUtc), version),
                static k => GameText.Format("social.last_seen_label", new TextArg("time", SocialTimeFormatter.FormatBucket(k.Bucket))));
        SocialControls.Line(
            spriteBatch, fonts.Ui, seen, x, card.Y + PresenceTop, width, chosen.Online ? UiPalette.SuccessText : UiPalette.TextMuted,
            UiMetrics.CaptionScale);

        if (GuildRoster.IsNamed(chosen, frame.SelfName))
        {
            GuildOwnRights.Draw(spriteBatch, fonts.Ui, frame.Snapshot.MyRank, frame.Snapshot.Members.Count, x, card.Y + RightsTop, width);
            return;
        }

        Label(spriteBatch, fonts, actions.Whisper, "social.action.whisper", frame.Pointer);
        Label(spriteBatch, fonts, actions.Rank, actions.Promotes ? "social.action.promote" : "social.action.demote", frame.Pointer);
        Label(spriteBatch, fonts, actions.Party, "social.action.invite_party", frame.Pointer);
        Label(spriteBatch, fonts, actions.Transfer, "social.action.make_leader", frame.Pointer);
        Label(spriteBatch, fonts, actions.Kick, "social.action.kick", frame.Pointer);
    }

    private static void Face(SpriteBatch spriteBatch, NineSliceUiSkin skin, in RectangleF bounds, UiButtonKind kind, SocialPointer pointer)
    {
        if (bounds.Width > 0f)
        {
            SocialControls.Button(spriteBatch, skin, in bounds, kind, pointer.State(in bounds));
        }
    }

    private static void Label(SpriteBatch spriteBatch, GameFontSet fonts, in RectangleF bounds, string key, SocialPointer pointer)
    {
        if (bounds.Width > 0f)
        {
            UiButton.DrawLabel(spriteBatch, fonts.Ui, GameText.Get(key), in bounds, pointer.State(in bounds), UiMetrics.CaptionScale);
        }
    }

    private bool TryGet(in SocialFrame frame, in GuildLayout layout, out GuildMemberEntry chosen, out ChosenMemberActions actions)
    {
        bool any = roster.TryGetChosen(frame.Snapshot, frame.State, frame.SelfName, out chosen);
        actions = any
            ? ChosenMemberActions.For(layout.MemberCard, chosen, frame.Snapshot.MyRank, GuildRoster.IsNamed(chosen, frame.SelfName))
            : default;
        return any;
    }
}

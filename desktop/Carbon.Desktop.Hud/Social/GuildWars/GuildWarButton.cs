// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Combat.War;
using Carbon.Desktop.Abstractions.World.Social;

namespace Carbon.Desktop.Hud.Social.GuildWars;

/// <summary>A button of the war panel and the request it makes.</summary>
/// <param name="Action">What it does, for its label and colour.</param>
/// <param name="Send">Makes the request; <see langword="false"/> when it could not go.</param>
/// <param name="AnswersChallenge">Whether only a member who may answer a challenge may press it.</param>
public sealed record GuildWarButton(GuildWarAction Action, Func<IGuildWarSession, bool> Send, bool AnswersChallenge)
{
    /// <summary>Gets the button that takes a challenge.</summary>
    public static GuildWarButton Accept { get; } = new(GuildWarAction.Accept, static wars => wars.TryAccept(), true);

    /// <summary>Gets the button that declines a challenge, or takes the own one back.</summary>
    public static GuildWarButton Decline { get; } = new(GuildWarAction.Decline, static wars => wars.TryDecline(), true);

    /// <summary>Gets the button that signs up.</summary>
    public static GuildWarButton SignUp { get; } = new(GuildWarAction.SignUp, static wars => wars.TrySignUp(), false);

    /// <summary>Gets the button that leaves the war.</summary>
    public static GuildWarButton Leave { get; } = new(GuildWarAction.Leave, static wars => wars.TryLeave(), false);
}

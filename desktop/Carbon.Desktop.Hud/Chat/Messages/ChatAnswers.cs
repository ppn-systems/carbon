// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.Chat;

namespace Carbon.Desktop.Hud.Chat.Messages;

/// <summary>The answers to what the player did, for a window that wants to say them too.</summary>
internal sealed class ChatAnswers
{
    /// <summary>Gets the newest answer (<see cref="ChatTabs.IsAnswer"/>), if any.</summary>
    public ChatLine? Latest { get; private set; }

    /// <summary>Gets how many answers have arrived.</summary>
    public int Count { get; private set; }

    /// <summary>Keeps an arriving line when it is an answer.</summary>
    public void Arrive(ChatLine line)
    {
        if (ChatTabs.IsAnswer(line))
        {
            this.Latest = line;
            this.Count++;
        }
    }
}

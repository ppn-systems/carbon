// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.App.Hud.Activities.Quests;

/// <summary>Which words of a letter are read: <c>quest.&lt;id&gt;.text</c>, <c>waiting</c> or <c>done</c>.</summary>
internal enum QuestLetterPart : byte
{
    /// <summary>The quest is offered.</summary>
    Text,

    /// <summary>The goal is open.</summary>
    Waiting,

    /// <summary>The goal can be handed in, or was.</summary>
    Done,
}

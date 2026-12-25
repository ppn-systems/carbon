// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Scenes.Joining;

/// <summary>What the player asked of a join card in one frame.</summary>
internal enum JoinCardAction
{
    None = 0,
    Submit = 1,
    Retry = 2,
    ChangeName = 3,
    ContinueAs = 4,
    Forget = 5,
}

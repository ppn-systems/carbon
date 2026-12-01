// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Abstractions.Chat;

/// <summary>What a typed chat input asks for (ADR-058).</summary>
public enum ChatCommandKind : byte
{
    /// <summary>Nothing to do (empty input).</summary>
    None = 0,

    /// <summary>Send <see cref="ChatCommand.Text"/> on <see cref="ChatCommand.Channel"/>.</summary>
    Send = 1,

    /// <summary>Switch the input channel (and whisper target) without sending.</summary>
    SwitchChannel = 2,

    /// <summary>Block <see cref="ChatCommand.TargetName"/>.</summary>
    Block = 3,

    /// <summary>Unblock <see cref="ChatCommand.TargetName"/>.</summary>
    Unblock = 4,

    /// <summary>An unknown command or a command missing its name.</summary>
    Invalid = 5,
}

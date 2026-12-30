// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Common;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Networking.Core.Transport;
using Nalix.SDK.Options;

namespace Carbon.Desktop.Networking.World.Lifecycle;

/// <summary>Why an entry failed, and what the player reads of it.</summary>
/// <param name="Kind">Why.</param>
/// <param name="Status">The status of an answer that said no.</param>
/// <param name="Cause">What was thrown, when something was.</param>
internal readonly record struct EntryFailure(EntryFailureKind Kind, OpStatus Status = default, Exception? Cause = null)
{
    /// <summary>Gets the words shown to the player.</summary>
    public string Text => this.Kind switch
    {
        EntryFailureKind.NoCharacter => GameText.Get("auth.no_character"),
        EntryFailureKind.ConfigTimeout => GameText.Get("auth.config_timeout"),
        EntryFailureKind.ConfigUnusable => this.Cause!.Message,
        EntryFailureKind.Busy => GameText.Get("auth.enter_busy"),
        EntryFailureKind.Refused => GameText.Format("auth.enter_failed", new TextArg("status", this.Status.ToString())),
        EntryFailureKind.Rejected => RequestRejections.EnterFailureText((RequestRejectedException)this.Cause!),
        EntryFailureKind.NoAnswer or _ => GameText.Get("auth.no_answer"),
    };
}

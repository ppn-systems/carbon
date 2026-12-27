// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Social.Chat;

namespace Carbon.Abstractions.Chat;

/// <summary>One chat line kept as evidence.</summary>
/// <param name="AtUtc">When it was sent.</param>
/// <param name="Channel">Where it was sent.</param>
/// <param name="Text">The line as typed, before the profanity mask.</param>
public readonly record struct ReportedChatLine(DateTimeOffset AtUtc, ChatChannel Channel, string Text);

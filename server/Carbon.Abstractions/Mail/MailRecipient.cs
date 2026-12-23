// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Abstractions.Mail;

/// <summary>A character a letter can go to.</summary>
/// <param name="CharacterId">Character id.</param>
/// <param name="Name">Name as the character was created.</param>
public sealed record MailRecipient(Guid CharacterId, string Name);

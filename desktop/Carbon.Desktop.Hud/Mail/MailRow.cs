// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Hud.Mail;

/// <summary>The strings of one letter in the list.</summary>
/// <param name="Sender">Who wrote it.</param>
/// <param name="Info">Time left and what it holds.</param>
public readonly record struct MailRow(string Sender, string Info);

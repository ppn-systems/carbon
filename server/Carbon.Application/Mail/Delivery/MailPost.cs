// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Abstractions.Mail;

namespace Carbon.Application.Mail.Delivery;

/// <summary>How the mail reaches players.</summary>
/// <param name="Sink">Sends the answers.</param>
/// <param name="FindOnline">Gets the connection of an online character by name, or 0.</param>
public sealed record MailPost(IMailOutboundSink Sink, Func<string, ulong> FindOnline);

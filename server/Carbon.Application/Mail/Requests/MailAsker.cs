// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Economy.Config;

namespace Carbon.Application.Mail.Requests;

/// <summary>Who asks, under which terms and when, once every letter that ran out is settled.</summary>
internal sealed record MailAsker(Guid CharacterId, string Name, MailConfig Config, long NowUnixMs);

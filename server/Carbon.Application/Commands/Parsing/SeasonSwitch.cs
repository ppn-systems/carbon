// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Common.Seasons;

namespace Carbon.Application.Commands.Parsing;

/// <summary>What <c>/season</c> was asked; no season follows the calendar again.</summary>
internal readonly record struct SeasonSwitch(SeasonKind? Forced);

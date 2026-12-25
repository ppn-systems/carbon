// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Application.Commands.Parsing;

/// <summary>What <c>/moon</c> was asked: to tell, or to set a phase (the wire byte, which may be the natural one).</summary>
internal readonly record struct MoonRequest(bool IsQuery, byte Phase);

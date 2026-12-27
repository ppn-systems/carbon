// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Entities.Attacks;

namespace Carbon.ScreenshotTool.Sheets;

/// <summary>A boss's signature attack: the area it hits and the effect it plays there.</summary>
internal readonly record struct BossBlow(AttackKind Kind, AttackAreaShape Shape, float Radius, float HalfAngleDeg, VfxClipId Vfx);

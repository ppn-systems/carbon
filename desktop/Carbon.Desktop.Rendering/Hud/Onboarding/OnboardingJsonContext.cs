// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Text.Json.Serialization;

namespace Carbon.Desktop.Rendering.Hud.Onboarding;

[JsonSerializable(typeof(OnboardingManifest))]
internal sealed partial class OnboardingJsonContext : JsonSerializerContext
{
}

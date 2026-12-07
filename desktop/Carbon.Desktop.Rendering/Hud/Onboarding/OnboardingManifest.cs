// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using Carbon.Desktop.Abstractions.Configuration;

namespace Carbon.Desktop.Rendering.Hud.Onboarding;

/// <summary>Deserialized <c>resources/ui/onboarding.json</c>: the first-session hints in the order they show (client only).</summary>
internal sealed class OnboardingManifest
{
    [JsonPropertyName("schemaVersion")]
    public int SchemaVersion { get; set; }

    [JsonPropertyName("hints")]
    public List<OnboardingHintEntry> Hints { get; set; } = [];

    /// <summary>Loads the shipped hints; an empty list when the file is missing or malformed.</summary>
    public static IReadOnlyList<OnboardingHint> LoadOrEmpty()
    {
        string? directory = ResourcePathLocator.TryFindDirectory("onboarding.json", "ui");
        if (directory is null)
        {
            return [];
        }

        try
        {
            OnboardingManifest? manifest = JsonSerializer.Deserialize(File.ReadAllBytes(Path.Combine(directory, "onboarding.json")), OnboardingJsonContext.Default.OnboardingManifest);
            return manifest is null ? [] : manifest.ToHints();
        }
        catch (Exception ex) when (ex is IOException or JsonException)
        {
            Console.Error.WriteLine($"[Onboarding] Ignoring onboarding.json: {ex.Message}");
            return [];
        }
    }

    /// <summary>Parses a trigger name; <see langword="false"/> for an unknown one.</summary>
    internal static bool TryParseTrigger(string name, out OnboardingTrigger trigger)
    {
        (bool ok, trigger) = name switch
        {
            "entered_world" => (true, OnboardingTrigger.EnteredWorld),
            "item_in_bag" => (true, OnboardingTrigger.ItemInBag),
            "interact_prompt" => (true, OnboardingTrigger.InteractPrompt),
            "level_up" => (true, OnboardingTrigger.LevelUp),
            _ => (false, OnboardingTrigger.EnteredWorld),
        };
        return ok;
    }

    /// <summary>Keeps the rows with an id, a known trigger and a text key, in file order.</summary>
    internal List<OnboardingHint> ToHints()
    {
        List<OnboardingHint> hints = new(this.Hints.Count);
        foreach (OnboardingHintEntry entry in this.Hints)
        {
            if (entry.Id.Length > 0 && entry.Text.Length > 0 && TryParseTrigger(entry.Trigger, out OnboardingTrigger trigger))
            {
                hints.Add(new OnboardingHint(entry.Id, trigger, entry.Text));
            }
            else
            {
                Console.Error.WriteLine($"[Onboarding] Skipping hint '{entry.Id}' with trigger '{entry.Trigger}'.");
            }
        }

        return hints;
    }
}

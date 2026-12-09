// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.IO;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Hud.Onboarding;
using Carbon.Testing;
using FluentAssertions;
using Xunit;
using Carbon.Desktop.Abstractions.Configuration.Ini;

namespace Carbon.Desktop.Tests;

/// <summary>First-session hints: data-driven from resources/ui/onboarding.json, one at a time, remembered once done.</summary>
public sealed class OnboardingTests
{
    private static readonly OnboardingHint[] s_hints =
    [
        new("move", OnboardingTrigger.EnteredWorld, "onboarding.move"),
        new("bag", OnboardingTrigger.ItemInBag, "onboarding.bag"),
        new("menu", OnboardingTrigger.EnteredWorld, "onboarding.menu"),
    ];

    [Fact]
    public void LoadOrEmpty_ShippedFile_HasLocalizedHintsWithKnownTriggers()
    {
        IReadOnlyList<OnboardingHint> hints = OnboardingManifest.LoadOrEmpty();
        hints.Should().NotBeEmpty("resources/ui/onboarding.json ships the first-session hints");
        IniDocument en = IniDocument.Load(Path.Combine(RepositoryPaths.Root, "resources", "localization", "en.ini"));
        IniDocument vi = IniDocument.Load(Path.Combine(RepositoryPaths.Root, "resources", "localization", "vi.ini"));
        foreach (OnboardingHint hint in hints)
        {
            en.TryGetValue(hint.TextKey, out _).Should().BeTrue($"{hint.TextKey} needs English text");
            vi.TryGetValue(hint.TextKey, out _).Should().BeTrue($"{hint.TextKey} needs Vietnamese text");
        }
    }

    [Fact]
    public void ToHints_UnknownTrigger_SkipsTheRow()
    {
        OnboardingManifest manifest = new()
        {
            Hints =
            [
                new OnboardingHintEntry { Id = "a", Trigger = "entered_world", Text = "x.a" },
                new OnboardingHintEntry { Id = "b", Trigger = "jumped_twice", Text = "x.b" },
            ],
        };

        manifest.ToHints().Should().Equal(new OnboardingHint("a", OnboardingTrigger.EnteredWorld, "x.a"));
    }

    [Fact]
    public void Step_TriggerNotFired_ShowsNothing()
    {
        OnboardingTracker tracker = new(s_hints, string.Empty, enabled: true);
        _ = tracker.Step(0.016f);
        tracker.Current.Should().BeNull("no first-session moment happened yet");
    }

    [Fact]
    public void Step_InFileOrder_ShowsTheFirstEligibleHintThenTheNextOnceDismissed()
    {
        OnboardingTracker tracker = new(s_hints, string.Empty, enabled: true);
        tracker.Signal(OnboardingTrigger.EnteredWorld);
        _ = tracker.Step(0.016f);
        tracker.Current!.Id.Should().Be("move");

        tracker.Dismiss();
        _ = tracker.Step(0.016f);
        tracker.Current!.Id.Should().Be("menu", "the bag hint waits for an item in the bag");

        tracker.Signal(OnboardingTrigger.ItemInBag);
        tracker.Dismiss();
        _ = tracker.Step(0.016f);
        tracker.Current!.Id.Should().Be("bag");
        tracker.DoneIds.Split(',').Should().BeEquivalentTo(["move", "menu"]);
    }

    [Fact]
    public void Step_AlreadyDoneIds_AreNotShownAgain()
    {
        OnboardingTracker tracker = new(s_hints, "move, menu", enabled: true);
        tracker.Signal(OnboardingTrigger.EnteredWorld);
        _ = tracker.Step(0.016f);
        tracker.Current.Should().BeNull("both entered-world hints are done from an earlier session");
    }

    [Fact]
    public void Step_HintLeftOnScreen_CountsAsDoneAndAsksToPersist()
    {
        OnboardingTracker tracker = new(s_hints, string.Empty, enabled: true);
        tracker.Signal(OnboardingTrigger.EnteredWorld);
        _ = tracker.Step(0.016f);
        tracker.Step(OnboardingTracker.AutoDoneSeconds - 1f).Should().BeFalse();
        tracker.Step(2f).Should().BeTrue("the hint was on screen long enough");
        tracker.Current.Should().BeNull();
        tracker.DoneIds.Should().Be("move");
    }

    [Fact]
    public void Disable_And_Suppressed_HideEveryHint()
    {
        OnboardingTracker tracker = new(s_hints, string.Empty, enabled: true) { IsSuppressed = true };
        tracker.Signal(OnboardingTrigger.EnteredWorld);
        _ = tracker.Step(0.016f);
        tracker.Current.Should().BeNull("screenshot runs hold hints back");

        tracker.IsSuppressed = false;
        _ = tracker.Step(0.016f);
        tracker.Current.Should().NotBeNull();
        tracker.Disable();
        _ = tracker.Step(0.016f);
        tracker.Current.Should().BeNull();
        tracker.IsEnabled.Should().BeFalse();
    }

    [Fact]
    public void UiSettings_Onboarding_RoundTripsThroughSettingsIni()
    {
        string path = Path.Combine(Path.GetTempPath(), $"carbon-onboarding-{System.Guid.NewGuid():N}.ini");
        try
        {
            new UiSettings { OnboardingEnabled = false, OnboardingDone = "move,bag" }.Save(path);
            UiSettings loaded = UiSettings.LoadOrDefault(path);
            loaded.OnboardingEnabled.Should().BeFalse();
            loaded.OnboardingDone.Should().Be("move,bag");
        }
        finally
        {
            File.Delete(path);
        }
    }
}

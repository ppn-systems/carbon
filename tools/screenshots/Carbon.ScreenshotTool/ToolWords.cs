// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Globalization;
using System.IO;
using Carbon.App.Abstractions.Configuration.Launch;
using Carbon.App.Abstractions.Session;
using Carbon.Graphics.OpenGL.Abstractions;

namespace Carbon.ScreenshotTool;

/// <summary>The scenario words that only this tool reads: the one place they are read. The client's own words are <c>DesktopOptions</c>.</summary>
internal sealed class ToolWords
{
    /// <summary>Gets where the picture is saved (<c>CARBON_SCREENSHOT_PATH</c>).</summary>
    public string ScreenshotPath { get; init; } = Path.Combine(Environment.CurrentDirectory, "screenshots", "world_capture.bmp");

    /// <summary>Gets <c>CARBON_CAPTURE_SCENE</c>, the menu screen asked for.</summary>
    public string CaptureScene { get; init; } = string.Empty;

    /// <summary>Gets <c>CARBON_CAPTURE_SUBJECT</c>, what the hero walks to.</summary>
    public string CaptureSubject { get; init; } = string.Empty;

    /// <summary>Gets <c>CARBON_CAPTURE_REST</c>, who must rest before the shot.</summary>
    public string CaptureRest { get; init; } = string.Empty;

    /// <summary>Gets a fixed mouse position in window pixels (<c>CARBON_CAPTURE_MOUSE=x,y</c>), for pictures of hover states.</summary>
    public (float X, float Y)? CaptureMouse { get; init; }

    /// <summary>Gets <c>CARBON_CAPTURE_TRAVEL</c>, the world to fly to.</summary>
    public string? Travel { get; init; }

    /// <summary>Gets <c>CARBON_CAPTURE_TOWER</c>, the floor of the tower to ask the Keeper for.</summary>
    public string? Tower { get; init; }

    /// <summary>Gets <c>CARBON_CAPTURE_SETTLE</c>, the frames the shot waits after it is due, for what eases in.</summary>
    public int Settle { get; init; }

    /// <summary>Gets <c>CARBON_CAPTURE_DREAD_LEVEL</c>, the dread (0 to 1) the picture shows under the ground.</summary>
    public float? DreadLevel { get; init; }

    /// <summary>Gets <c>CARBON_CAPTURE_DEEP_ARRIVAL</c>, seconds into the naming of the land under the hero.</summary>
    public float? DeepArrivalAge { get; init; }

    /// <summary>Gets <c>CARBON_CAPTURE_DEATH_AGE</c>, the seconds since the fall the picture is held at.</summary>
    public float? DeathAge { get; init; }

    /// <summary>Gets <c>CARBON_CAPTURE_JOURNEY</c>, the journey to prepare.</summary>
    public string? Journey { get; init; }

    /// <summary>Gets <c>CARBON_CAPTURE_FLIGHT_FRAME</c>.</summary>
    public string? FlightFrame { get; init; }

    /// <summary>Gets whether <c>CARBON_CAPTURE_REDUCE_MOTION=1</c>.</summary>
    public bool ReduceMotion { get; init; }

    /// <summary>Gets <c>CARBON_PREVIEW_AGE</c>, seconds into a moment preview at the shot.</summary>
    public string? PreviewAge { get; init; }

    /// <summary>Gets <c>CARBON_OMEN_SECONDS</c>, the time left of the boss omen sample; 40 when not given.</summary>
    public float OmenSeconds { get; init; }

    /// <summary>
    /// Gets <c>CARBON_CAPTURE_DREAD</c>, a sign of the underworld to pin: <c>kind:dx:dy:age:step</c>, its place in tiles
    /// from the hero, its age at the shot and what each further frame adds.
    /// </summary>
    public string? Dread { get; init; }

    /// <summary>Gets <c>CARBON_CAPTURE_CAST</c>, the skill to cast.</summary>
    public string? Cast { get; init; }

    /// <summary>Gets <c>CARBON_CAPTURE_ACT</c>, the work to do.</summary>
    public string? Act { get; init; }

    /// <summary>Gets whether <c>CARBON_CAPTURE_PET_FEED=1</c>.</summary>
    public bool PetMeal { get; init; }

    /// <summary>Gets whether <c>CARBON_CAPTURE_FLY=1</c> takes off in Creative Mode.</summary>
    public bool Fly { get; init; }

    /// <summary>Gets <c>CARBON_CAPTURE_VOYAGE</c>, the sailing plan.</summary>
    public string? Voyage { get; init; }

    /// <summary>Gets <c>CARBON_CAPTURE_FISHING</c>, the fishing plan.</summary>
    public string? Fishing { get; init; }

    /// <summary>Gets <c>CARBON_CAPTURE_COMBINE</c>, the gem kind to combine and <c>:all</c> for all of it.</summary>
    public string? Combine { get; init; }

    /// <summary>Gets <c>CARBON_CAPTURE_REVEAL</c>, the made-up draw the reveal shows: <c>common</c> or <c>rarest</c>.</summary>
    public string? Reveal { get; init; }

    /// <summary>Gets <c>CARBON_CAPTURE_SUMMON</c>, the monsters to call.</summary>
    public string Summon { get; init; } = string.Empty;

    /// <summary>Gets <c>CARBON_CAPTURE_STEPS</c>, the requests whose notice is shown.</summary>
    public string Steps { get; init; } = string.Empty;

    /// <summary>Gets whether <c>CARBON_EQUIP_ARMOR=1</c>.</summary>
    public bool EquipArmor { get; init; }

    /// <summary>Gets <c>CARBON_AUCTION_PRICE</c>, the price of the first listing; 250 when not given.</summary>
    public long AuctionPrice { get; init; }

    /// <summary>Gets <c>CARBON_CRAFTING_SEARCH</c>.</summary>
    public string? CraftingSearch { get; init; }

    /// <summary>Gets <c>CARBON_CRAFTING_ITEM</c>.</summary>
    public string? CraftingItem { get; init; }

    /// <summary>Gets the ping the HUD shows (<c>CARBON_CAPTURE_PING</c>): a time, or <c>none</c>; 42 when not given.</summary>
    public PingReading Ping { get; init; }

    /// <summary>Gets whether <c>CARBON_CAPTURE_DEBUG=1</c> shows the debug panel over a sample.</summary>
    public bool Debug { get; init; }

    /// <summary>Gets the OpenGL profile to draw with: <c>CARBON_GL_PROFILE=es</c> for OpenGL ES 3.0, 3.3 core when not given.</summary>
    public GraphicsProfile Profile { get; init; }

    // A word that names no profile would leave a run that looks like ES and drew with core.
    private static GraphicsProfile ProfileOf(string? word) => word switch
    {
        null or "core" => GraphicsProfile.Core33,
        "es" => GraphicsProfile.Es30,
        _ => throw new ArgumentException($"CARBON_GL_PROFILE is '{word}'; it takes 'core' or 'es'."),
    };

    /// <summary>Reads the words with <paramref name="get"/>, the environment's reader.</summary>
    public static ToolWords Read(Func<string, string?> get)
    {
        ArgumentNullException.ThrowIfNull(get);
        EnvironmentWords words = new(get);
        ToolWords shipped = new();
        return new ToolWords
        {
            ScreenshotPath = words.Raw("CARBON_SCREENSHOT_PATH") ?? shipped.ScreenshotPath,
            CaptureScene = words.Word("CARBON_CAPTURE_SCENE") ?? string.Empty,
            CaptureSubject = words.Word("CARBON_CAPTURE_SUBJECT") ?? string.Empty,
            CaptureRest = words.Word("CARBON_CAPTURE_REST") ?? string.Empty,
            CaptureMouse = words.Point("CARBON_CAPTURE_MOUSE"),
            Travel = get("CARBON_CAPTURE_TRAVEL"),
            Tower = get("CARBON_CAPTURE_TOWER"),
            Settle = int.TryParse(get("CARBON_CAPTURE_SETTLE"), CultureInfo.InvariantCulture, out int settle) ? settle : 0,
            DreadLevel = float.TryParse(get("CARBON_CAPTURE_DREAD_LEVEL"), CultureInfo.InvariantCulture, out float dread) ? dread : null,
            DeepArrivalAge = float.TryParse(get("CARBON_CAPTURE_DEEP_ARRIVAL"), CultureInfo.InvariantCulture, out float age) ? age : null,
            DeathAge = float.TryParse(get("CARBON_CAPTURE_DEATH_AGE"), CultureInfo.InvariantCulture, out float fallen) ? fallen : null,
            Journey = get("CARBON_CAPTURE_JOURNEY"),
            FlightFrame = get("CARBON_CAPTURE_FLIGHT_FRAME"),
            ReduceMotion = get("CARBON_CAPTURE_REDUCE_MOTION") == "1",
            PreviewAge = get("CARBON_PREVIEW_AGE"),
            OmenSeconds = float.TryParse(get("CARBON_OMEN_SECONDS"), CultureInfo.InvariantCulture, out float seconds) ? seconds : 40f,
            Cast = get("CARBON_CAPTURE_CAST"),
            Act = get("CARBON_CAPTURE_ACT"),
            PetMeal = get("CARBON_CAPTURE_PET_FEED") == "1",
            Fly = get("CARBON_CAPTURE_FLY") == "1",
            Voyage = get("CARBON_CAPTURE_VOYAGE"),
            Fishing = get("CARBON_CAPTURE_FISHING"),
            Combine = get("CARBON_CAPTURE_COMBINE"),
            Reveal = get("CARBON_CAPTURE_REVEAL"),
            Summon = get("CARBON_CAPTURE_SUMMON") ?? string.Empty,
            Steps = get("CARBON_CAPTURE_STEPS") ?? string.Empty,
            Dread = get("CARBON_CAPTURE_DREAD"),
            EquipArmor = get("CARBON_EQUIP_ARMOR") == "1",
            AuctionPrice = long.TryParse(get("CARBON_AUCTION_PRICE"), NumberStyles.None, CultureInfo.InvariantCulture, out long price) && price > 0L
                ? price
                : 250L,
            CraftingSearch = get("CARBON_CRAFTING_SEARCH"),
            CraftingItem = get("CARBON_CRAFTING_ITEM"),
            Ping = CaptureDebugSample.Ping(get("CARBON_CAPTURE_PING")),
            Debug = get("CARBON_CAPTURE_DEBUG") == "1",
            Profile = ProfileOf(words.Word("CARBON_GL_PROFILE")),
        };
    }
}

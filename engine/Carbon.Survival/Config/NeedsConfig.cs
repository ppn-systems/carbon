// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using Carbon.Primitives.Validation;
using Carbon.Survival.Components;
using Carbon.Survival.Serialization;

namespace Carbon.Survival.Config;

/// <summary>
/// Tuning for the survival needs systems, loaded from <c>resources/config/needs.json</c>.
/// Rates are expressed per real minute; thresholds are fractions of the need's maximum.
/// </summary>
public sealed class NeedsConfig
{
    /// <summary>Gets the food capacity.</summary>
    [JsonInclude]
    public float FoodMax { get; internal set; } = 100f;

    /// <summary>Gets the food drained per minute at activity multiplier 1 (walking).</summary>
    [JsonInclude]
    public float FoodDecayPerMinute { get; internal set; } = 100f / 60f;

    /// <summary>Gets the per-activity multipliers for food drain.</summary>
    [JsonRequired, JsonInclude]
    public ActivityRates FoodActivity { get; internal set; } = new()
    {
        Idle = 0.5f,
        Walking = 1f,
        Sprinting = 2f,
        Fighting = 1.75f,
        Swimming = 2.5f,
        Resting = 0.4f,
    };

    /// <summary>Gets the food fraction below which the entity is <see cref="HungerState.Hungry"/>.</summary>
    [JsonInclude]
    public float HungryThreshold { get; internal set; } = 0.25f;

    /// <summary>Gets the food fraction below which the entity is <see cref="HungerState.UrgentlyHungry"/>.</summary>
    [JsonInclude]
    public float UrgentlyHungryThreshold { get; internal set; } = 0.125f;

    /// <summary>Gets the food fraction at or above which eating is refused (overeating cap).</summary>
    [JsonInclude]
    public float FullThreshold { get; internal set; } = 0.9f;

    /// <summary>Gets the mood offset while hungry.</summary>
    [JsonInclude]
    public float HungryMood { get; internal set; } = -6f;

    /// <summary>Gets the mood offset while urgently hungry.</summary>
    [JsonInclude]
    public float UrgentlyHungryMood { get; internal set; } = -12f;

    /// <summary>Gets the mood offset while starving.</summary>
    [JsonInclude]
    public float StarvingMood { get; internal set; } = -20f;

    /// <summary>Gets the movement and attack speed multiplier while urgently hungry.</summary>
    [JsonInclude]
    public float UrgentlyHungrySpeedScale { get; internal set; } = 0.8f;

    /// <summary>Gets the movement and attack speed multiplier while starving.</summary>
    [JsonInclude]
    public float StarvingSpeedScale { get; internal set; } = 0.65f;

    /// <summary>Gets the malnutrition severity gained per minute while starving.</summary>
    [JsonInclude]
    public float MalnutritionGainPerMinute { get; internal set; } = 0.1f;

    /// <summary>Gets the malnutrition severity recovered per minute while not starving.</summary>
    [JsonInclude]
    public float MalnutritionRecoveryPerMinute { get; internal set; } = 0.05f;

    /// <summary>Gets the seconds between starvation damage pulses.</summary>
    [JsonInclude]
    public float StarvationDamageIntervalSeconds { get; internal set; } = 5f;

    /// <summary>Gets the flat damage of each starvation pulse.</summary>
    [JsonInclude]
    public float StarvationDamageBase { get; internal set; } = 0.25f;

    /// <summary>Gets the extra pulse damage per point of malnutrition severity (0..1).</summary>
    [JsonInclude]
    public float StarvationDamagePerSeverity { get; internal set; } = 1f;

    /// <summary>Gets a value indicating whether rest drains at all. Hosts without a rest action set this to false.</summary>
    [JsonInclude]
    public bool RestEnabled { get; internal set; } = true;

    /// <summary>Gets the rest capacity.</summary>
    [JsonInclude]
    public float RestMax { get; internal set; } = 100f;

    /// <summary>Gets the rest drained per minute at activity multiplier 1 while awake.</summary>
    [JsonInclude]
    public float RestDecayPerMinute { get; internal set; } = 100f / 120f;

    /// <summary>Gets the per-activity multipliers for rest drain (the resting entry is ignored).</summary>
    [JsonRequired, JsonInclude]
    public ActivityRates RestActivity { get; internal set; } = new()
    {
        Idle = 0.8f,
        Walking = 1f,
        Sprinting = 1.5f,
        Fighting = 1.5f,
        Swimming = 1.5f,
        Resting = 0f,
    };

    /// <summary>Gets the rest recovered per minute while sleeping in a bed (the reference recovery rate).</summary>
    [JsonInclude]
    public float RestRecoveryPerMinute { get; internal set; } = 10f;

    /// <summary>Gets the fraction of <see cref="RestRecoveryPerMinute"/> recovered while sitting.</summary>
    [JsonInclude]
    public float SitRecoveryMultiplier { get; internal set; } = 0.3f;

    /// <summary>Gets the recovery multiplier for sleeping in a bed inside an enclosed, roofed room.</summary>
    [JsonInclude]
    public float ComfortRecoveryMultiplier { get; internal set; } = 1.5f;

    /// <summary>Gets the room rest bonus added while sleeping in a bed in a bedroom (ADR-125).</summary>
    [JsonInclude]
    public float BedroomRestBonus { get; internal set; } = 0.5f;

    /// <summary>Gets how far (in tiles) a bed may be from the player to sleep in it.</summary>
    [JsonInclude]
    public float BedReachTiles { get; internal set; } = 1.6f;

    /// <summary>Gets the rest fraction below which the entity is <see cref="RestState.Tired"/>.</summary>
    [JsonInclude]
    public float TiredThreshold { get; internal set; } = 0.28f;

    /// <summary>Gets the rest fraction below which the entity is <see cref="RestState.VeryTired"/>.</summary>
    [JsonInclude]
    public float VeryTiredThreshold { get; internal set; } = 0.14f;

    /// <summary>Gets the mood offset while tired.</summary>
    [JsonInclude]
    public float TiredMood { get; internal set; } = -6f;

    /// <summary>Gets the mood offset while very tired.</summary>
    [JsonInclude]
    public float VeryTiredMood { get; internal set; } = -12f;

    /// <summary>Gets the mood offset while exhausted.</summary>
    [JsonInclude]
    public float ExhaustedMood { get; internal set; } = -18f;

    /// <summary>Gets the movement and attack speed multiplier while very tired.</summary>
    [JsonInclude]
    public float VeryTiredSpeedScale { get; internal set; } = 0.93f;

    /// <summary>Gets the movement and attack speed multiplier while exhausted (health regen is also blocked).</summary>
    [JsonInclude]
    public float ExhaustedSpeedScale { get; internal set; } = 0.85f;

    /// <summary>Gets the baseline mood with no thoughts.</summary>
    [JsonInclude]
    public float MoodBaseline { get; internal set; } = 50f;

    /// <summary>Gets the mood below which the entity is <see cref="MoodState.Miserable"/>.</summary>
    [JsonInclude]
    public float MiserableBelow { get; internal set; } = 20f;

    /// <summary>Gets the mood below which the entity is <see cref="MoodState.Stressed"/>.</summary>
    [JsonInclude]
    public float StressedBelow { get; internal set; } = 35f;

    /// <summary>Gets the mood at or above which the entity is <see cref="MoodState.Content"/>.</summary>
    [JsonInclude]
    public float ContentAtOrAbove { get; internal set; } = 65f;

    /// <summary>Gets the mood at or above which the entity is <see cref="MoodState.Happy"/>.</summary>
    [JsonInclude]
    public float HappyAtOrAbove { get; internal set; } = 85f;

    /// <summary>Gets the seconds food poisoning lasts.</summary>
    [JsonInclude]
    public float PoisonDurationSeconds { get; internal set; } = 120f;

    /// <summary>Gets the mood offset while poisoned.</summary>
    [JsonInclude]
    public float PoisonMood { get; internal set; } = -12f;

    /// <summary>Gets the movement and attack speed multiplier while poisoned.</summary>
    [JsonInclude]
    public float PoisonSpeedScale { get; internal set; } = 0.85f;

    /// <summary>
    /// Parses and validates a <c>needs.json</c> payload.
    /// </summary>
    /// <param name="json">JSON object text.</param>
    /// <returns>The validated configuration.</returns>
    /// <exception cref="InvalidDataException">Thrown when the payload is empty or a value is out of range.</exception>
    public static NeedsConfig LoadFromJson(string json)
    {
        ArgumentNullException.ThrowIfNull(json);

        NeedsConfig config = JsonSerializer.Deserialize(json, SurvivalJsonContext.Default.NeedsConfig)
            ?? throw new InvalidDataException("needs.json is empty.");
        config.Validate();
        return config;
    }

    /// <summary>
    /// Creates a fully fed and rested needs component at baseline mood.
    /// </summary>
    /// <returns>The initial component.</returns>
    public NeedsComponent CreateFullNeeds() => new()
    {
        Food = this.FoodMax,
        FoodMax = this.FoodMax,
        Rest = this.RestMax,
        RestMax = this.RestMax,
        Mood = this.MoodBaseline,
        Activity = NeedsActivity.Idle,
        Hunger = HungerState.Fed,
        Fatigue = RestState.Rested,
        MoodBand = this.ClassifyMood(this.MoodBaseline),
        MoveSpeedScale = 1f,
        AttackSpeedScale = 1f,
    };

    /// <summary>
    /// Classifies a mood value into a <see cref="MoodState"/> band.
    /// </summary>
    /// <param name="mood">Mood value, 0..100.</param>
    /// <returns>The mood band.</returns>
    public MoodState ClassifyMood(float mood) =>
        mood < this.MiserableBelow ? MoodState.Miserable
        : mood < this.StressedBelow ? MoodState.Stressed
        : mood >= this.HappyAtOrAbove ? MoodState.Happy
        : mood >= this.ContentAtOrAbove ? MoodState.Content
        : MoodState.Neutral;

    /// <summary>
    /// Classifies a food fraction into a <see cref="HungerState"/>.
    /// </summary>
    /// <param name="foodFraction">Food level as a 0..1 fraction.</param>
    /// <returns>The hunger state.</returns>
    public HungerState ClassifyHunger(float foodFraction) =>
        foodFraction <= 0f ? HungerState.Starving
        : foodFraction < this.UrgentlyHungryThreshold ? HungerState.UrgentlyHungry
        : foodFraction < this.HungryThreshold ? HungerState.Hungry
        : HungerState.Fed;

    /// <summary>
    /// Classifies a rest fraction into a <see cref="RestState"/>.
    /// </summary>
    /// <param name="restFraction">Rest level as a 0..1 fraction.</param>
    /// <returns>The rest state.</returns>
    public RestState ClassifyRest(float restFraction) =>
        restFraction <= 0f ? RestState.Exhausted
        : restFraction < this.VeryTiredThreshold ? RestState.VeryTired
        : restFraction < this.TiredThreshold ? RestState.Tired
        : RestState.Rested;

    /// <summary>
    /// Checks every value against its allowed range.
    /// </summary>
    /// <exception cref="InvalidDataException">Thrown when a value is out of range or thresholds are misordered.</exception>
    public void Validate()
    {
        ConfigRange.Require(this.FoodMax, 1f, 10_000f, "needs.json", "foodMax");
        ConfigRange.Require(this.FoodDecayPerMinute, 0.001f, 1_000f, "needs.json", "foodDecayPerMinute");
        ConfigRange.Require(this.HungryThreshold, 0.01f, 1f, "needs.json", "hungryThreshold");
        ConfigRange.Require(this.UrgentlyHungryThreshold, 0.001f, this.HungryThreshold, "needs.json", "urgentlyHungryThreshold");
        ConfigRange.Require(this.FullThreshold, this.HungryThreshold, 1f, "needs.json", "fullThreshold");
        ConfigRange.Require(this.HungryMood, -100f, 0f, "needs.json", "hungryMood");
        ConfigRange.Require(this.UrgentlyHungryMood, -100f, this.HungryMood, "needs.json", "urgentlyHungryMood");
        ConfigRange.Require(this.StarvingMood, -100f, this.UrgentlyHungryMood, "needs.json", "starvingMood");
        ConfigRange.Require(this.UrgentlyHungrySpeedScale, 0.1f, 1f, "needs.json", "urgentlyHungrySpeedScale");
        ConfigRange.Require(this.StarvingSpeedScale, 0.1f, this.UrgentlyHungrySpeedScale, "needs.json", "starvingSpeedScale");
        ConfigRange.Require(this.MalnutritionGainPerMinute, 0.001f, 1f, "needs.json", "malnutritionGainPerMinute");
        ConfigRange.Require(this.MalnutritionRecoveryPerMinute, 0f, 1f, "needs.json", "malnutritionRecoveryPerMinute");
        ConfigRange.Require(this.StarvationDamageIntervalSeconds, 0.1f, 600f, "needs.json", "starvationDamageIntervalSeconds");
        ConfigRange.Require(this.StarvationDamageBase, 0f, 1_000f, "needs.json", "starvationDamageBase");
        ConfigRange.Require(this.StarvationDamagePerSeverity, 0f, 1_000f, "needs.json", "starvationDamagePerSeverity");
        ConfigRange.Require(this.RestMax, 1f, 10_000f, "needs.json", "restMax");
        ConfigRange.Require(this.RestDecayPerMinute, 0f, 1_000f, "needs.json", "restDecayPerMinute");
        ConfigRange.Require(this.RestRecoveryPerMinute, 0f, 10_000f, "needs.json", "restRecoveryPerMinute");
        ConfigRange.Require(this.TiredThreshold, 0.01f, 1f, "needs.json", "tiredThreshold");
        ConfigRange.Require(this.VeryTiredThreshold, 0.001f, this.TiredThreshold, "needs.json", "veryTiredThreshold");
        ConfigRange.Require(this.TiredMood, -100f, 0f, "needs.json", "tiredMood");
        ConfigRange.Require(this.VeryTiredMood, -100f, this.TiredMood, "needs.json", "veryTiredMood");
        ConfigRange.Require(this.ExhaustedMood, -100f, this.VeryTiredMood, "needs.json", "exhaustedMood");
        ConfigRange.Require(this.VeryTiredSpeedScale, 0.1f, 1f, "needs.json", "veryTiredSpeedScale");
        ConfigRange.Require(this.ExhaustedSpeedScale, 0.1f, this.VeryTiredSpeedScale, "needs.json", "exhaustedSpeedScale");
        ConfigRange.Require(this.SitRecoveryMultiplier, 0f, 1f, "needs.json", "sitRecoveryMultiplier");
        ConfigRange.Require(this.ComfortRecoveryMultiplier, 1f, 10f, "needs.json", "comfortRecoveryMultiplier");
        ConfigRange.Require(this.BedroomRestBonus, 0f, 5f, "needs.json", "bedroomRestBonus");
        ConfigRange.Require(this.BedReachTiles, 0.5f, 5f, "needs.json", "bedReachTiles");
        ConfigRange.Require(this.MoodBaseline, 0f, 100f, "needs.json", "moodBaseline");
        ConfigRange.Require(this.MiserableBelow, 0f, 100f, "needs.json", "miserableBelow");
        ConfigRange.Require(this.StressedBelow, this.MiserableBelow, 100f, "needs.json", "stressedBelow");
        ConfigRange.Require(this.ContentAtOrAbove, this.StressedBelow, 100f, "needs.json", "contentAtOrAbove");
        ConfigRange.Require(this.HappyAtOrAbove, this.ContentAtOrAbove, 100f, "needs.json", "happyAtOrAbove");
        ConfigRange.Require(this.PoisonDurationSeconds, 0f, 3_600f, "needs.json", "poisonDurationSeconds");
        ConfigRange.Require(this.PoisonMood, -100f, 0f, "needs.json", "poisonMood");
        ConfigRange.Require(this.PoisonSpeedScale, 0.1f, 1f, "needs.json", "poisonSpeedScale");

        this.FoodActivity.Validate("foodActivity");
        this.RestActivity.Validate("restActivity");
    }
}

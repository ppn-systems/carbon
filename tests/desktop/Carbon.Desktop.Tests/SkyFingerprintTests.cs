// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Contracts.Common.Worlds;
using Carbon.Contracts.Maps.Environment;
using Carbon.Desktop.Rendering.Atmospherics;
using Carbon.Desktop.Rendering.Common;
using Carbon.Desktop.Rendering.Composition;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>
/// The numbers of the sky, taken as one value each: the light of every hour, moon, weather and event, how it eases over
/// uneven frames, and when a thunderstorm flashes. A change of how the sky is built must not change them.
/// </summary>
public sealed class SkyFingerprintTests
{
    private const float Dt = 1f / 60f;

    [Fact]
    public void Light_OfEveryHourMoonWeatherEventVisionAndWorld_IsUnchanged()
    {
        Fingerprint print = new();

        foreach (WorldKind kind in new[] { WorldKind.Overworld, WorldKind.Dungeon })
        {
            foreach (bool nightVision in new[] { false, true })
            {
                foreach (NightEventPhase phase in new[] { NightEventPhase.None, NightEventPhase.Warning, NightEventPhase.Active })
                {
                    foreach (WeatherKind weather in new[] { WeatherKind.Clear, WeatherKind.Rain, WeatherKind.Thunder })
                    {
                        foreach (MoonPhase moon in Enum.GetValues<MoonPhase>())
                        {
                            for (int hour = 0; hour < 24; hour++)
                            {
                                Sky sky = new(hour, forcedRain: null);
                                sky.World(kind);
                                sky.NightVision(nightVision);
                                sky.Weather(weather, weather == WeatherKind.Clear ? 0f : weather == WeatherKind.Rain ? 0.6f : 1f);
                                sky.Lunar(moon, phase == NightEventPhase.None ? NightEventKind.None : NightEventKind.BloodMoon, phase);
                                sky.Update(0f);
                                sky.AddTo(print);
                            }
                        }
                    }
                }
            }
        }

        print.Value.Should().Be(1596566908199521784UL);
    }

    [Fact]
    public void Easing_OverUnevenFramesWithChangesOfWeather_IsUnchanged()
    {
        Fingerprint print = new();
        Sky sky = new(17.5f, forcedRain: null);
        sky.Lunar(MoonPhase.FullMoon, NightEventKind.None, NightEventPhase.None);
        sky.Update(0f);
        int flashing = 0;

        for (int frame = 0; frame < 200; frame++)
        {
            switch (frame)
            {
                case 20:
                    sky.Weather(WeatherKind.Rain, 0.7f);
                    break;
                case 50:
                    sky.Weather(WeatherKind.Thunder, 1f);
                    break;
                case 70:
                    sky.ReduceFlashes();
                    break;
                case 90:
                    sky.Lunar(MoonPhase.NewMoon, NightEventKind.BloodMoon, NightEventPhase.Warning);
                    break;
                case 120:
                    sky.Lunar(MoonPhase.NewMoon, NightEventKind.BloodMoon, NightEventPhase.Active);
                    sky.NightVision(true);
                    break;
                case 140:
                    sky.World(WorldKind.Dungeon);
                    break;
                case 160:
                    sky.World(WorldKind.Overworld);
                    sky.NightVision(false);
                    break;
                case 180:
                    sky.Weather(WeatherKind.Clear, 0f);
                    break;
                default:
                    break;
            }

            // Uneven frames: some stalled, some longer than the easing takes in one step. Odd blocks run as online
            // frames do (the server's hour, then the animation clock), even blocks as the offline day cycle does.
            float dt = (frame % 7) switch { 0 => 0f, 1 => 0.4f, 2 => 0.1f, 3 => 1.3f, _ => Dt * (1 + (frame % 3)) };
            if (frame / 25 % 2 == 0)
            {
                sky.Update(dt);
            }
            else
            {
                sky.Update(0f);
                sky.Animate(dt);
            }

            flashing += sky.Flash > 0.05f ? 1 : 0;
            sky.AddTo(print);
        }

        flashing.Should().BeGreaterThan(0, "the easing is measured under a flash too");
        print.Value.Should().Be(8612260942473123103UL);
    }

    [Fact]
    public void Lightning_OverTenMinutes_StrikesAtTheSameTimes()
    {
        Fingerprint print = new();
        Sky sky = new(23f, forcedRain: null);
        sky.Weather(WeatherKind.Thunder, 0.8f);
        sky.Update(0f);
        List<int> strikes = new();
        float last = 0f;

        for (int frame = 0; frame < 36_000; frame++)
        {
            // A dry spell and a walk through a cave in the middle of the storm.
            if (frame == 9000)
            {
                sky.Weather(WeatherKind.Rain, 0.8f);
            }
            else if (frame == 12_000)
            {
                sky.Weather(WeatherKind.Thunder, 0.8f);
            }
            else if (frame == 20_000)
            {
                sky.World(WorldKind.Dungeon);
            }
            else if (frame == 23_000)
            {
                sky.World(WorldKind.Overworld);
            }

            sky.Update(0f);
            sky.Animate(Dt);
            float flash = sky.Flash;
            if (flash > last)
            {
                strikes.Add(frame);
            }

            last = flash;
            print.Add(flash);
        }

        foreach (int strike in strikes)
        {
            print.Add(strike);
        }

        strikes.Should().HaveCountGreaterThan(20);
        print.Value.Should().Be(7504614990587101344UL);
    }

    // What a fingerprint reads and sets of the sky; only this adapter follows the shape of the classes.
    private sealed class Sky(float hour, bool? forcedRain)
    {
        private readonly WorldSky _sky = new(hour, 1440f, forcedRain);

        public float Flash => _sky.Storm.Flash;

        public void ReduceFlashes() => _sky.Feel = new ImpactFeelOptions(ReduceFlashes: true);

        public void World(WorldKind kind) => _sky.Enter(kind);

        public void NightVision(bool active) => _sky.Scene.NightVisionActive = active;

        public void Weather(WeatherKind weather, float rain) => _sky.Report.Hear(new ServerSky(Weather: weather, RainIntensity: rain));

        public void Lunar(MoonPhase moon, NightEventKind nightEvent, NightEventPhase phase) =>
            _sky.Report.Hear(new ServerSky(Moon: moon, NightEvent: nightEvent, NightEventPhase: phase));

        public void Update(float dt) => _sky.Update(dt);

        public void Animate(float dt) => _sky.Animate(dt);

        public void AddTo(Fingerprint print)
        {
            SkyLight light = _sky.Scene.Light;
            print.Add(light.Ambient);
            print.Add(light.Night);
            print.Add(light.NightDepth);
            print.Add(light.Moon);
            print.Add(light.BloodMoon);
            print.Add(light.BloodWarning);
            print.Add(light.Rain);
            print.Add(light.Darkness);
            print.Add(_sky.Scene.Gloom);
            print.Add(_sky.Clock.Hour);
        }
    }

    // FNV-1a over values rounded to a hundred-thousandth, which a byte of colour is far from seeing.
    private sealed class Fingerprint
    {
        public ulong Value { get; private set; } = 14695981039346656037UL;

        public void Add(Vector3 value)
        {
            this.Add(value.X);
            this.Add(value.Y);
            this.Add(value.Z);
        }

        public void Add(float value)
        {
            long rounded = (long)MathF.Round(value * 100_000f);
            for (int shift = 0; shift < 64; shift += 8)
            {
                this.Value = (this.Value ^ (byte)(rounded >> shift)) * 1099511628211UL;
            }
        }
    }
}

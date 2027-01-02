// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;

using Carbon.ScreenshotTool.Previews;

namespace Carbon.ScreenshotTool.Drivers;

/// <summary>Every driver of a world scenario. A new driver is its own file and one line here.</summary>
internal static class DriverList
{
    /// <summary>
    /// Builds the drivers in order: updates and steering run down the list, the wait is asked up the list, so the subject,
    /// first to steer, is last to judge the picture.
    /// </summary>
    public static IReadOnlyList<CaptureDriver> Create(CaptureSetup setup, UiPreview preview)
    {
        EquipArmorDriver equip = new(setup);
        List<CaptureDriver> drivers =
        [
            new CaptureSubject(setup.Words.CaptureSubject),
            new RestCaptureDriver(setup.Session, setup.Words.CaptureRest),
            new ReducedMotionDriver(setup),
            new UnderworldDriver(setup),
            new EnchantCaptureDriver(setup),
            equip,
            new NoticeCaptureDriver(setup),
            new TravelCaptureDriver(setup, equip),
            new TowerCaptureDriver(setup),
            new RevealCaptureDriver(setup),
            new JourneyCaptureDriver(setup.Session, setup.Words.Journey),
            preview,
            new SkillCastCaptureDriver(setup.Session, setup.Words.Cast),
            new ActCaptureDriver(setup.Session, setup.Words.Act),
            new ArrivalCaptureDriver(setup),
            new CreativeFlightCaptureDriver(setup),
            new VoyageCaptureDriver(setup),
            new FishingCaptureDriver(setup),
            new PetMealDriver(setup.Session, setup.Words.PetMeal),
            new FestivalShopDriver(setup),
            new ChestCaptureDriver(setup),
            new AuctionCaptureDriver(setup),
            new SaleWarningCaptureDriver(setup),
            new CombineCaptureDriver(setup),
        ];
        drivers.Add(new ModalDriver(setup, drivers.Exists(static driver => driver.OpensItsOwnWindow)));
        return drivers;
    }
}

using System;
using UnityEngine;
using Verse;

namespace ThrowItem
{
    public class ThrowItemMod : Mod
    {
        private static readonly ThrowItemSettings FallbackSettings = new ThrowItemSettings();

        public static ThrowItemMod Instance { get; private set; }
        public static ThrowItemSettings Settings => Instance?.settings ?? FallbackSettings;

        private readonly ThrowItemSettings settings;

        public ThrowItemMod(ModContentPack content) : base(content)
        {
            Instance = this;
            settings = GetSettings<ThrowItemSettings>();
        }

        public override string SettingsCategory()
        {
            return "ThrowItem_SettingsCategory".Translate();
        }

        public override void DoSettingsWindowContents(Rect inRect)
        {
            Listing_Standard listing = new Listing_Standard();
            listing.Begin(inRect);

            // 1. Max throw weight
            settings.maxThrowWeight = (float)Math.Round(
                listing.SliderLabeled(
                    "ThrowItem_Setting_MaxWeight".Translate(settings.maxThrowWeight.ToString("0.0")),
                    settings.maxThrowWeight,
                    0.1f,
                    50.0f,
                    0.5f,
                    "ThrowItem_Setting_MaxWeightDesc".Translate()),
                1);

            // 2. Max throw count
            settings.maxThrowCount = Mathf.RoundToInt(
                listing.SliderLabeled(
                    "ThrowItem_Setting_MaxCount".Translate(settings.maxThrowCount),
                    settings.maxThrowCount,
                    1f,
                    75f,
                    0.5f,
                    "ThrowItem_Setting_MaxCountDesc".Translate()));

            listing.GapLine();

            // 3. Shooting skill -> throw range
            settings.baseThrowRange = (float)Math.Round(
                listing.SliderLabeled(
                    "ThrowItem_Setting_BaseRange".Translate(settings.baseThrowRange.ToString("0.0")),
                    settings.baseThrowRange,
                    1.0f,
                    20.0f,
                    0.5f,
                    "ThrowItem_Setting_BaseRangeDesc".Translate()),
                1);

            settings.rangePerShootingLevel = (float)Math.Round(
                listing.SliderLabeled(
                    "ThrowItem_Setting_RangePerLevel".Translate(settings.rangePerShootingLevel.ToString("0.00")),
                    settings.rangePerShootingLevel,
                    0.0f,
                    3.0f,
                    0.5f,
                    "ThrowItem_Setting_RangePerLevelDesc".Translate()),
                2);

            float lv0 = settings.baseThrowRange;
            float lv10 = settings.baseThrowRange + 10f * settings.rangePerShootingLevel;
            float lv20 = settings.baseThrowRange + 20f * settings.rangePerShootingLevel;
            GUI.color = new Color(0.75f, 0.9f, 1.0f);
            listing.Label("ThrowItem_Setting_RangePreview".Translate(
                lv0.ToString("0.0"),
                lv10.ToString("0.0"),
                lv20.ToString("0.0")));
            GUI.color = Color.white;

            listing.GapLine();

            // 4. Over-wall throwing toggle (blocked when roofed)
            listing.CheckboxLabeled(
                "ThrowItem_Setting_AllowOverWalls".Translate(),
                ref settings.allowThrowOverWalls,
                "ThrowItem_Setting_AllowOverWallsDesc".Translate());

            listing.Gap(6f);

            // 5. Gizmo button toggle
            listing.CheckboxLabeled(
                "ThrowItem_Setting_ShowGizmo".Translate(),
                ref settings.showGizmoButton,
                "ThrowItem_Setting_ShowGizmoDesc".Translate());

            listing.Gap(6f);

            // 6. Visual flight speed
            settings.throwSpeed = (float)Math.Round(
                listing.SliderLabeled(
                    "ThrowItem_Setting_ThrowSpeed".Translate(settings.throwSpeed.ToString("0")),
                    settings.throwSpeed,
                    8.0f,
                    40.0f,
                    0.5f,
                    "ThrowItem_Setting_ThrowSpeedDesc".Translate()),
                0);

            listing.Gap(16f);

            if (listing.ButtonText("ThrowItem_Setting_ResetDefaults".Translate()))
            {
                settings.Reset();
            }

            listing.End();
            base.DoSettingsWindowContents(inRect);
        }
    }
}

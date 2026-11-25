using UnityEngine;
using Verse;

namespace ThrowItem
{
    public class ThrowItemSettings : ModSettings
    {
        public const float DefaultMaxThrowWeight = 5.0f;
        public const int DefaultMaxThrowCount = 1;
        public const float DefaultBaseThrowRange = 4.0f;
        public const float DefaultRangePerShootingLevel = 0.6f;
        public const bool DefaultAllowThrowOverWalls = false;
        public const bool DefaultShowGizmoButton = true;
        public const float DefaultThrowSpeed = 18.0f;

        public float maxThrowWeight = DefaultMaxThrowWeight;
        public int maxThrowCount = DefaultMaxThrowCount;
        public float baseThrowRange = DefaultBaseThrowRange;
        public float rangePerShootingLevel = DefaultRangePerShootingLevel;
        public bool allowThrowOverWalls = DefaultAllowThrowOverWalls;
        public bool showGizmoButton = DefaultShowGizmoButton;
        public float throwSpeed = DefaultThrowSpeed;

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref maxThrowWeight, "maxThrowWeight", DefaultMaxThrowWeight);
            Scribe_Values.Look(ref maxThrowCount, "maxThrowCount", DefaultMaxThrowCount);
            Scribe_Values.Look(ref baseThrowRange, "baseThrowRange", DefaultBaseThrowRange);
            Scribe_Values.Look(ref rangePerShootingLevel, "rangePerShootingLevel", DefaultRangePerShootingLevel);
            Scribe_Values.Look(ref allowThrowOverWalls, "allowThrowOverWalls", DefaultAllowThrowOverWalls);
            Scribe_Values.Look(ref showGizmoButton, "showGizmoButton", DefaultShowGizmoButton);
            Scribe_Values.Look(ref throwSpeed, "throwSpeed", DefaultThrowSpeed);

            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                ClampValues();
            }
        }

        public void ClampValues()
        {
            maxThrowWeight = Mathf.Clamp(maxThrowWeight, 0.1f, 50.0f);
            maxThrowCount = Mathf.Clamp(maxThrowCount, 1, 75);
            baseThrowRange = Mathf.Clamp(baseThrowRange, 1.0f, 20.0f);
            rangePerShootingLevel = Mathf.Clamp(rangePerShootingLevel, 0.0f, 3.0f);
            throwSpeed = Mathf.Clamp(throwSpeed, 8.0f, 40.0f);
        }

        public void Reset()
        {
            maxThrowWeight = DefaultMaxThrowWeight;
            maxThrowCount = DefaultMaxThrowCount;
            baseThrowRange = DefaultBaseThrowRange;
            rangePerShootingLevel = DefaultRangePerShootingLevel;
            allowThrowOverWalls = DefaultAllowThrowOverWalls;
            showGizmoButton = DefaultShowGizmoButton;
            throwSpeed = DefaultThrowSpeed;
        }
    }
}

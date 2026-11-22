using System;
using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace ThrowItem
{
    public static class ThrowUtility
    {
        public static ThrowItemSettings Settings => ThrowItemMod.Settings;

        public static int GetShootingLevel(Pawn pawn)
        {
            if (pawn?.skills == null)
            {
                return 0;
            }

            SkillRecord shooting = pawn.skills.GetSkill(SkillDefOf.Shooting);
            if (shooting == null || shooting.TotallyDisabled)
            {
                return 0;
            }

            return Mathf.Max(0, shooting.Level);
        }

        public static float GetMaxThrowRange(Pawn thrower)
        {
            int level = GetShootingLevel(thrower);
            return Mathf.Max(1.0f, Settings.baseThrowRange + level * Settings.rangePerShootingLevel);
        }

        public static bool CanThrowerThrow(Pawn thrower, out string failReason)
        {
            if (thrower == null || !thrower.Spawned || thrower.Map == null)
            {
                failReason = "ThrowItem_Fail_NotSpawned".Translate();
                return false;
            }

            if (thrower.Dead || thrower.Downed || thrower.InMentalState)
            {
                failReason = "ThrowItem_Fail_Incapacitated".Translate();
                return false;
            }

            if (thrower.health?.capacities == null || !thrower.health.capacities.CapableOf(PawnCapacityDefOf.Manipulation))
            {
                failReason = "ThrowItem_Fail_NoManipulation".Translate();
                return false;
            }

            failReason = null;
            return true;
        }

        public static bool IsInPawnInventory(Pawn pawn, Thing item)
        {
            if (pawn?.inventory?.innerContainer == null || item == null || item.Destroyed)
            {
                return false;
            }

            return pawn.inventory.innerContainer.Contains(item);
        }

        public static int GetMaxThrowableCount(Pawn thrower, Thing item, out string failReason)
        {
            if (!IsInPawnInventory(thrower, item))
            {
                failReason = "ThrowItem_Fail_NotInInventory".Translate();
                return 0;
            }

            float unitMass = Mathf.Max(0f, item.GetStatValue(StatDefOf.Mass));
            float maxWeight = Mathf.Max(0.01f, Settings.maxThrowWeight);

            if (unitMass > maxWeight + 0.0001f)
            {
                failReason = "ThrowItem_Fail_TooHeavy".Translate(
                    unitMass.ToString("0.##"),
                    maxWeight.ToString("0.##"));
                return 0;
            }

            int maxByWeight = unitMass <= 0.0001f
                ? item.stackCount
                : Mathf.FloorToInt((maxWeight + 0.0001f) / unitMass);

            int maxCount = Mathf.Min(item.stackCount, Mathf.Max(1, Settings.maxThrowCount), maxByWeight);
            if (maxCount < 1)
            {
                failReason = "ThrowItem_Fail_TooHeavy".Translate(
                    unitMass.ToString("0.##"),
                    maxWeight.ToString("0.##"));
                return 0;
            }

            failReason = null;
            return maxCount;
        }

        public static bool CanThrowToTarget(Pawn thrower, Pawn target, out string failReason, out bool isOverWall)
        {
            isOverWall = false;

            if (!CanThrowerThrow(thrower, out failReason))
            {
                return false;
            }

            if (target == null || target == thrower || !target.Spawned || target.Map != thrower.Map || target.Dead)
            {
                failReason = "ThrowItem_Fail_InvalidTarget".Translate();
                return false;
            }

            if (target.HostileTo(thrower))
            {
                failReason = "ThrowItem_Fail_HostileTarget".Translate();
                return false;
            }

            float distance = thrower.Position.DistanceTo(target.Position);
            float maxRange = GetMaxThrowRange(thrower);
            if (distance > maxRange + 0.05f)
            {
                failReason = "ThrowItem_Fail_OutOfRange".Translate(
                    distance.ToString("0.0"),
                    maxRange.ToString("0.0"));
                return false;
            }

            if (thrower.Position == target.Position)
            {
                failReason = null;
                return true;
            }

            Map map = thrower.Map;
            bool hasDirectLOS = GenSight.LineOfSight(thrower.Position, target.Position, map, skipFirstCell: true);
            if (hasDirectLOS)
            {
                failReason = null;
                isOverWall = false;
                return true;
            }

            // Line of sight is blocked by wall or obstacle
            if (!Settings.allowThrowOverWalls)
            {
                failReason = "ThrowItem_Fail_NoLineOfSight".Translate();
                return false;
            }

            // Throwing over walls is enabled, but disallowed if any roof exists on thrower, target, or flight path
            if (HasAnyRoofAlongThrowPath(thrower.Position, target.Position, map))
            {
                failReason = "ThrowItem_Fail_RoofBlocked".Translate();
                return false;
            }

            isOverWall = true;
            failReason = null;
            return true;
        }

        public static bool HasAnyRoofAlongThrowPath(IntVec3 start, IntVec3 end, Map map)
        {
            if (map == null)
            {
                return true;
            }

            if (start.InBounds(map) && start.Roofed(map))
            {
                return true;
            }

            if (end.InBounds(map) && end.Roofed(map))
            {
                return true;
            }

            foreach (IntVec3 cell in GenSight.PointsOnLineOfSight(start, end))
            {
                if (cell.InBounds(map) && cell.Roofed(map))
                {
                    return true;
                }
            }

            foreach (IntVec3 cell in GenSight.BresenhamCellsBetween(start, end))
            {
                if (cell.InBounds(map) && cell.Roofed(map))
                {
                    return true;
                }
            }

            return false;
        }

        public static bool HasAnyInventoryItems(Pawn pawn)
        {
            return pawn?.inventory?.innerContainer != null && pawn.inventory.innerContainer.Count > 0;
        }

        public static string FormatThingWithCount(Thing item, int count)
        {
            if (item == null)
            {
                return string.Empty;
            }

            string baseName = item.LabelNoCount;
            return count > 1 ? $"{baseName} x{count}" : baseName;
        }

        public static void OrderThrowJob(Pawn thrower, Pawn target, Thing item, int count)
        {
            if (thrower == null || target == null || item == null || count < 1)
            {
                return;
            }

            Job job = JobMaker.MakeJob(ThrowItemDefOf.ThrowItem_ThrowToPawn, target, item);
            job.count = count;
            thrower.jobs.TryTakeOrderedJob(job, JobTag.Misc);
        }

        public static void ChooseCountThen(Pawn thrower, Thing item, Action<int> onCountSelected)
        {
            int maxCount = GetMaxThrowableCount(thrower, item, out string failReason);
            if (maxCount <= 0)
            {
                if (!string.IsNullOrEmpty(failReason))
                {
                    Messages.Message(failReason, thrower, MessageTypeDefOf.RejectInput, historical: false);
                }
                return;
            }

            if (maxCount == 1)
            {
                onCountSelected(1);
                return;
            }

            float unitMass = Mathf.Max(0f, item.GetStatValue(StatDefOf.Mass));
            Dialog_Slider slider = new Dialog_Slider(
                val => "ThrowItem_Slider_ChooseCount".Translate(
                    item.LabelNoCount,
                    val,
                    (unitMass * val).ToString("0.##")),
                1,
                maxCount,
                val => onCountSelected(Mathf.Clamp(val, 1, maxCount)),
                startingValue: 1);

            Find.WindowStack.Add(slider);
        }

        public static void OpenItemPickerForTarget(Pawn thrower, Pawn target)
        {
            if (thrower?.inventory?.innerContainer == null || thrower.inventory.innerContainer.Count == 0)
            {
                return;
            }

            List<FloatMenuOption> options = new List<FloatMenuOption>();
            foreach (Thing item in thrower.inventory.innerContainer)
            {
                if (item == null || item.Destroyed)
                {
                    continue;
                }

                Thing localItem = item;
                int maxCount = GetMaxThrowableCount(thrower, localItem, out string failReason);
                if (maxCount <= 0)
                {
                    string disabledLabel = "ThrowItem_Menu_ItemEntryDisabled".Translate(localItem.LabelCap, failReason);
                    options.Add(new FloatMenuOption(disabledLabel, null, localItem, Color.gray));
                }
                else
                {
                    float unitMass = Mathf.Max(0f, localItem.GetStatValue(StatDefOf.Mass));
                    string label = "ThrowItem_Menu_ItemEntry".Translate(localItem.LabelCap, unitMass.ToString("0.##"));
                    options.Add(new FloatMenuOption(label, () =>
                    {
                        ChooseCountThen(thrower, localItem, count => OrderThrowJob(thrower, target, localItem, count));
                    }, localItem, Color.white));
                }
            }

            if (options.Count == 0)
            {
                options.Add(new FloatMenuOption("ThrowItem_Menu_NoThrowableItems".Translate(), null));
            }

            Find.WindowStack.Add(new FloatMenu(options));
        }

        public static void OpenItemPickerForTargeting(Pawn thrower)
        {
            if (thrower?.inventory?.innerContainer == null || thrower.inventory.innerContainer.Count == 0)
            {
                return;
            }

            List<Thing> throwableItems = new List<Thing>();
            List<FloatMenuOption> options = new List<FloatMenuOption>();

            foreach (Thing item in thrower.inventory.innerContainer)
            {
                if (item == null || item.Destroyed)
                {
                    continue;
                }

                Thing localItem = item;
                int maxCount = GetMaxThrowableCount(thrower, localItem, out string failReason);
                if (maxCount <= 0)
                {
                    string disabledLabel = "ThrowItem_Menu_ItemEntryDisabled".Translate(localItem.LabelCap, failReason);
                    options.Add(new FloatMenuOption(disabledLabel, null, localItem, Color.gray));
                }
                else
                {
                    throwableItems.Add(localItem);
                    float unitMass = Mathf.Max(0f, localItem.GetStatValue(StatDefOf.Mass));
                    string label = "ThrowItem_Menu_ItemEntry".Translate(localItem.LabelCap, unitMass.ToString("0.##"));
                    options.Add(new FloatMenuOption(label, () =>
                    {
                        ChooseCountThen(thrower, localItem, count =>
                            ThrowTargetingUtility.BeginTargetingPawn(thrower, localItem, count));
                    }, localItem, Color.white));
                }
            }

            // Shortcut: if the pawn only has 1 item in inventory and it is throwable, skip the picker menu
            if (options.Count == 1 && throwableItems.Count == 1)
            {
                Thing onlyItem = throwableItems[0];
                ChooseCountThen(thrower, onlyItem, count =>
                    ThrowTargetingUtility.BeginTargetingPawn(thrower, onlyItem, count));
                return;
            }

            if (options.Count == 0)
            {
                options.Add(new FloatMenuOption("ThrowItem_Menu_NoThrowableItems".Translate(), null));
            }

            Find.WindowStack.Add(new FloatMenu(options));
        }

        public static FloatMenuOption BuildGearContextMenuOption(Pawn thrower, Thing item)
        {
            if (thrower == null || item == null || !IsInPawnInventory(thrower, item))
            {
                return null;
            }

            if (!CanThrowerThrow(thrower, out string throwerFail))
            {
                return new FloatMenuOption(
                    "ThrowItem_Menu_ThrowToNearbyPawnDisabled".Translate(throwerFail),
                    null);
            }

            int maxCount = GetMaxThrowableCount(thrower, item, out string itemFail);
            if (maxCount <= 0)
            {
                return new FloatMenuOption(
                    "ThrowItem_Menu_ThrowToNearbyPawnDisabled".Translate(itemFail),
                    null);
            }

            return new FloatMenuOption(
                "ThrowItem_Menu_ThrowToNearbyPawn".Translate(),
                () =>
                {
                    ChooseCountThen(thrower, item, count =>
                        ThrowTargetingUtility.BeginTargetingPawn(thrower, item, count));
                });
        }
    }
}

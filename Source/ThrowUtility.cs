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

        public static bool IsEquippedWeapon(Pawn pawn, Thing item)
        {
            if (pawn?.equipment == null || item == null || item.Destroyed)
            {
                return false;
            }

            return item is ThingWithComps eq && pawn.equipment.Contains(eq);
        }

        public static bool IsThrowableSourceOnPawn(Pawn pawn, Thing item)
        {
            return IsInPawnInventory(pawn, item) || IsEquippedWeapon(pawn, item);
        }

        public static bool HasAnyThrowableSources(Pawn pawn)
        {
            if (pawn == null)
            {
                return false;
            }

            if (pawn.equipment?.AllEquipmentListForReading != null && pawn.equipment.AllEquipmentListForReading.Count > 0)
            {
                return true;
            }

            return pawn.inventory?.innerContainer != null && pawn.inventory.innerContainer.Count > 0;
        }

        public static IEnumerable<Thing> GetThrowableSourceItems(Pawn pawn)
        {
            if (pawn == null)
            {
                yield break;
            }

            if (pawn.equipment?.AllEquipmentListForReading != null)
            {
                List<ThingWithComps> equipped = pawn.equipment.AllEquipmentListForReading;
                for (int i = 0; i < equipped.Count; i++)
                {
                    ThingWithComps eq = equipped[i];
                    if (eq != null && !eq.Destroyed)
                    {
                        yield return eq;
                    }
                }
            }

            if (pawn.inventory?.innerContainer != null)
            {
                ThingOwner<Thing> inv = pawn.inventory.innerContainer;
                for (int i = 0; i < inv.Count; i++)
                {
                    Thing item = inv[i];
                    if (item != null && !item.Destroyed)
                    {
                        yield return item;
                    }
                }
            }
        }

        public static int GetMaxThrowableCount(Pawn thrower, Thing item, out string failReason)
        {
            bool inInventory = IsInPawnInventory(thrower, item);
            bool isEquipped = !inInventory && IsEquippedWeapon(thrower, item);

            if (!inInventory && !isEquipped)
            {
                failReason = "ThrowItem_Fail_NotInInventory".Translate();
                return 0;
            }

            if (isEquipped && !EquipmentUtility.QuestLodgerCanUnequip(item, thrower))
            {
                failReason = "ThrowItem_Fail_CannotUnequip".Translate();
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

            if (isEquipped)
            {
                failReason = null;
                return 1;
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
                // Direct line of sight (not over a wall): always allowed even if both cells are roofed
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

            // Over-wall throw is disallowed if either thrower's cell or target's cell is roofed
            if (thrower.Position.Roofed(map) || target.Position.Roofed(map))
            {
                failReason = "ThrowItem_Fail_RoofBlocked".Translate();
                return false;
            }

            // Endpoints are both unroofed: thin roofs in between are fine, but thick roofs (overhead mountain) still block
            if (HasThickRoofAlongThrowPath(thrower.Position, target.Position, map))
            {
                failReason = "ThrowItem_Fail_ThickRoofBlocked".Translate();
                return false;
            }

            isOverWall = true;
            failReason = null;
            return true;
        }

        public static bool HasThickRoofAlongThrowPath(IntVec3 start, IntVec3 end, Map map)
        {
            if (map == null)
            {
                return true;
            }

            foreach (IntVec3 cell in GenSight.PointsOnLineOfSight(start, end))
            {
                if (IsThickRoofed(cell, map))
                {
                    return true;
                }
            }

            foreach (IntVec3 cell in GenSight.BresenhamCellsBetween(start, end))
            {
                if (IsThickRoofed(cell, map))
                {
                    return true;
                }
            }

            return false;
        }

        private static bool IsThickRoofed(IntVec3 cell, Map map)
        {
            if (!cell.InBounds(map))
            {
                return false;
            }

            RoofDef roof = cell.GetRoof(map);
            return roof != null && roof.isThickRoof;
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

        public static string FormatSourceMenuLabel(Pawn thrower, Thing item)
        {
            if (item == null)
            {
                return string.Empty;
            }

            if (IsEquippedWeapon(thrower, item))
            {
                return "ThrowItem_Menu_EquippedTag".Translate(item.LabelCap);
            }

            return item.LabelCap;
        }

        public static void OrderThrowJob(Pawn thrower, Pawn target, Thing item, int count)
        {
            if (thrower == null || target == null || item == null || count < 1)
            {
                return;
            }

            if (!CanThrowToTarget(thrower, target, out string targetFail, out _))
            {
                if (!string.IsNullOrEmpty(targetFail))
                {
                    Messages.Message(targetFail, target, MessageTypeDefOf.RejectInput, historical: false);
                }
                return;
            }

            int maxAllowed = GetMaxThrowableCount(thrower, item, out string itemFail);
            if (maxAllowed <= 0)
            {
                if (!string.IsNullOrEmpty(itemFail))
                {
                    Messages.Message(itemFail, thrower, MessageTypeDefOf.RejectInput, historical: false);
                }
                return;
            }

            Job job = JobMaker.MakeJob(ThrowItemDefOf.ThrowItem_ThrowToPawn, target, item);
            job.count = Mathf.Clamp(count, 1, maxAllowed);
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

        public static string FormatItemMenuEntry(Pawn thrower, Thing item)
        {
            string displayName = FormatSourceMenuLabel(thrower, item);
            float unitMass = Mathf.Max(0f, item.GetStatValue(StatDefOf.Mass));
            string key = item.stackCount > 1 ? "ThrowItem_Menu_ItemEntryStack" : "ThrowItem_Menu_ItemEntry";
            return key.Translate(displayName, unitMass.ToString("0.##"));
        }

        public static void OpenItemPickerForTarget(Pawn thrower, Pawn target)
        {
            if (!HasAnyThrowableSources(thrower))
            {
                return;
            }

            List<FloatMenuOption> options = new List<FloatMenuOption>();
            foreach (Thing item in GetThrowableSourceItems(thrower))
            {
                Thing localItem = item;
                string displayName = FormatSourceMenuLabel(thrower, localItem);
                int maxCount = GetMaxThrowableCount(thrower, localItem, out string failReason);
                if (maxCount <= 0)
                {
                    string disabledLabel = "ThrowItem_Menu_ItemEntryDisabled".Translate(displayName, failReason);
                    options.Add(new FloatMenuOption(disabledLabel, null, localItem, Color.gray));
                }
                else
                {
                    string label = FormatItemMenuEntry(thrower, localItem);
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
            if (!HasAnyThrowableSources(thrower))
            {
                return;
            }

            List<Thing> throwableItems = new List<Thing>();
            List<FloatMenuOption> options = new List<FloatMenuOption>();

            foreach (Thing item in GetThrowableSourceItems(thrower))
            {
                Thing localItem = item;
                string displayName = FormatSourceMenuLabel(thrower, localItem);
                int maxCount = GetMaxThrowableCount(thrower, localItem, out string failReason);
                if (maxCount <= 0)
                {
                    string disabledLabel = "ThrowItem_Menu_ItemEntryDisabled".Translate(displayName, failReason);
                    options.Add(new FloatMenuOption(disabledLabel, null, localItem, Color.gray));
                }
                else
                {
                    throwableItems.Add(localItem);
                    string label = FormatItemMenuEntry(thrower, localItem);
                    options.Add(new FloatMenuOption(label, () =>
                    {
                        ChooseCountThen(thrower, localItem, count =>
                            ThrowTargetingUtility.BeginTargetingPawn(thrower, localItem, count));
                    }, localItem, Color.white));
                }
            }

            // Shortcut: if the pawn only has 1 throwable item total, skip the picker menu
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
            if (thrower == null || item == null || !IsThrowableSourceOnPawn(thrower, item))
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

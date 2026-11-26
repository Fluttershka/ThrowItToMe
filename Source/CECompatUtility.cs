using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using Verse;

namespace ThrowItem
{
    /// <summary>
    /// Soft compatibility bridge for Combat Extended (CETeam.CombatExtended)
    /// and CE - Magazine Fed (kuwa.ce.magazinefed), using cached reflection with zero hard dependencies.
    /// </summary>
    [StaticConstructorOnStartup]
    public static class CECompatUtility
    {
        private static readonly Type CompInventoryType;
        private static readonly MethodInfo UpdateInventoryMethod;
        private static readonly MethodInfo CanFitInInventoryMethod;

        private static readonly MethodInfo NotifyHoldTrackerItemMethod;
        private static readonly MethodInfo GetHoldRecordsMethod;
        private static readonly MethodInfo GetMagazineAwareStackCountMethod;
        private static readonly FieldInfo HoldRecordDefField;
        private static readonly FieldInfo HoldRecordCountField;
        private static readonly FieldInfo HoldRecordPickedUpField;

        private static readonly Type CemfMagazineType;
        private static readonly FieldInfo PreferredPlanIndexField;

        private static readonly Type CemfCompWeaponMagazineType;
        private static readonly FieldInfo PendingSelectedMagField;
        private static readonly FieldInfo InsertedMagPlanIndexField;

        public static bool IsCEActive => CompInventoryType != null;
        public static bool IsCEMagazineFedActive => CemfMagazineType != null;

        static CECompatUtility()
        {
            CompInventoryType = AccessTools.TypeByName("CombatExtended.CompInventory");
            if (CompInventoryType != null)
            {
                UpdateInventoryMethod = AccessTools.Method(CompInventoryType, "UpdateInventory", Type.EmptyTypes);
                CanFitInInventoryMethod = AccessTools.Method(
                    CompInventoryType,
                    "CanFitInInventory",
                    new[] { typeof(Thing), typeof(int).MakeByRefType(), typeof(bool), typeof(bool) });
            }

            Type holdTrackerType = AccessTools.TypeByName("CombatExtended.Utility_HoldTracker");
            if (holdTrackerType != null)
            {
                NotifyHoldTrackerItemMethod = AccessTools.Method(
                    holdTrackerType,
                    "Notify_HoldTrackerItem",
                    new[] { typeof(Pawn), typeof(Thing), typeof(int) });

                GetHoldRecordsMethod = AccessTools.Method(
                    holdTrackerType,
                    "GetHoldRecords",
                    new[] { typeof(Pawn) });

                GetMagazineAwareStackCountMethod = AccessTools.Method(
                    holdTrackerType,
                    "GetMagazineAwareStackCount",
                    new[] { typeof(Pawn), typeof(ThingDef) });
            }

            Type holdRecordType = AccessTools.TypeByName("CombatExtended.HoldRecord");
            if (holdRecordType != null)
            {
                HoldRecordDefField = AccessTools.Field(holdRecordType, "_def");
                HoldRecordCountField = AccessTools.Field(holdRecordType, "count");
                HoldRecordPickedUpField = AccessTools.Field(holdRecordType, "pickedUp");
            }

            CemfMagazineType = AccessTools.TypeByName("CE_MagazineFed.Thing_CEMagazine");
            if (CemfMagazineType != null)
            {
                PreferredPlanIndexField = AccessTools.Field(CemfMagazineType, "preferredPlanIndex");
            }

            CemfCompWeaponMagazineType = AccessTools.TypeByName("CE_MagazineFed.CompWeaponMagazine");
            if (CemfCompWeaponMagazineType != null)
            {
                PendingSelectedMagField = AccessTools.Field(CemfCompWeaponMagazineType, "pendingSelectedMag");
                InsertedMagPlanIndexField = AccessTools.Field(CemfCompWeaponMagazineType, "insertedMagPlanIndex");
            }
        }

        private static ThingComp GetCompInventory(Pawn pawn)
        {
            if (CompInventoryType == null || pawn == null)
            {
                return null;
            }

            List<ThingComp> comps = pawn.AllComps;
            if (comps == null)
            {
                return null;
            }

            for (int i = 0; i < comps.Count; i++)
            {
                ThingComp comp = comps[i];
                if (comp != null && CompInventoryType.IsInstanceOfType(comp))
                {
                    return comp;
                }
            }

            return null;
        }

        /// <summary>
        /// Refreshes CE's CompInventory weight, bulk, and cached ammo lists immediately.
        /// </summary>
        public static void UpdateInventory(Pawn pawn)
        {
            if (UpdateInventoryMethod == null || pawn == null)
            {
                return;
            }

            ThingComp compInv = GetCompInventory(pawn);
            if (compInv == null)
            {
                return;
            }

            try
            {
                UpdateInventoryMethod.Invoke(compInv, null);
            }
            catch (Exception ex)
            {
                Log.WarningOnce($"[ThrowItem] Failed to invoke CE CompInventory.UpdateInventory: {ex.Message}", 73910421);
            }
        }

        /// <summary>
        /// Checks whether the target pawn can fit the full item stack in their inventory.
        /// Uses CE's CompInventory (Weight + Bulk) when Combat Extended is active, otherwise falls back to vanilla MassUtility.
        /// </summary>
        public static bool CanFitInInventory(Pawn pawn, Thing item)
        {
            if (pawn == null || item == null)
            {
                return false;
            }

            if (CanFitInInventoryMethod != null)
            {
                ThingComp compInv = GetCompInventory(pawn);
                if (compInv != null)
                {
                    try
                    {
                        UpdateInventoryMethod?.Invoke(compInv, null);
                        object[] args = new object[] { item, 0, false, false };
                        bool canFit = (bool)CanFitInInventoryMethod.Invoke(compInv, args);
                        int fitCount = args[1] is int c ? c : 0;
                        return canFit && fitCount >= item.stackCount;
                    }
                    catch (Exception ex)
                    {
                        Log.WarningOnce($"[ThrowItem] Failed to invoke CE CompInventory.CanFitInInventory: {ex.Message}", 73910422);
                    }
                }
            }

            return !MassUtility.WillBeOverEncumberedAfterPickingUp(pawn, item, item.stackCount);
        }

        /// <summary>
        /// Returns true if the given item is a CE-MagazineFed physical magazine (Thing_CEMagazine).
        /// </summary>
        public static bool IsCEMagazine(Thing item)
        {
            return CemfMagazineType != null && item != null && CemfMagazineType.IsInstanceOfType(item);
        }

        /// <summary>
        /// Resets preferredPlanIndex to -1 when a CE-MagazineFed magazine is thrown to another pawn,
        /// preventing slot index collisions with the receiver's own magazine plans.
        /// </summary>
        public static void ResetMagazinePlanIndex(Thing item)
        {
            if (!IsCEMagazine(item) || PreferredPlanIndexField == null)
            {
                return;
            }

            try
            {
                PreferredPlanIndexField.SetValue(item, -1);
            }
            catch (Exception ex)
            {
                Log.WarningOnce($"[ThrowItem] Failed to reset CE-MagazineFed preferredPlanIndex: {ex.Message}", 73910423);
            }
        }

        /// <summary>
        /// Clears owner-specific CE-MagazineFed weapon references (pendingSelectedMag &amp; insertedMagPlanIndex)
        /// when a firearm is thrown to another pawn, while preserving the inserted magazine and loaded rounds.
        /// </summary>
        public static void OnWeaponThrownFromOwner(Thing item)
        {
            if (CemfCompWeaponMagazineType == null || item is not ThingWithComps twc || twc.AllComps == null)
            {
                return;
            }

            try
            {
                List<ThingComp> comps = twc.AllComps;
                for (int i = 0; i < comps.Count; i++)
                {
                    ThingComp comp = comps[i];
                    if (comp != null && CemfCompWeaponMagazineType.IsInstanceOfType(comp))
                    {
                        PendingSelectedMagField?.SetValue(comp, null);
                        InsertedMagPlanIndexField?.SetValue(comp, -1);
                    }
                }
            }
            catch (Exception ex)
            {
                Log.WarningOnce($"[ThrowItem] Failed to sanitize CE-MagazineFed CompWeaponMagazine on thrown weapon: {ex.Message}", 73910425);
            }
        }

        /// <summary>
        /// Counts how many units of <paramref name="def"/> the pawn already carries BEFORE adding a thrown item.
        /// </summary>
        public static int GetExistingHoldableCount(Pawn pawn, ThingDef def)
        {
            if (pawn == null || def == null)
            {
                return 0;
            }

            int count = 0;
            if (GetMagazineAwareStackCountMethod != null)
            {
                try
                {
                    count = (int)GetMagazineAwareStackCountMethod.Invoke(null, new object[] { pawn, def });
                }
                catch
                {
                    count = pawn.inventory?.innerContainer?.TotalStackCountOfDef(def) ?? 0;
                }
            }
            else
            {
                count = pawn.inventory?.innerContainer?.TotalStackCountOfDef(def) ?? 0;
            }

            if (pawn.equipment?.Primary != null && pawn.equipment.Primary.def == def)
            {
                count += 1;
            }

            return count;
        }

        private static object FindHoldRecord(IList records, ThingDef def)
        {
            if (records == null || def == null || HoldRecordDefField == null)
            {
                return null;
            }

            for (int i = 0; i < records.Count; i++)
            {
                object rec = records[i];
                if (rec != null && ReferenceEquals(HoldRecordDefField.GetValue(rec), def))
                {
                    return rec;
                }
            }

            return null;
        }

        /// <summary>
        /// Registers an item received by throw in CE's HoldTracker without double-counting,
        /// and sets <c>pickedUp = true</c> whenever the item is present in the receiver's inventory
        /// (keeping <c>pickedUp = false</c> when only in <c>equipment.Primary</c> so CE's <c>HoldTrackerCleanUp</c>
        /// does not prune the protection record).
        /// </summary>
        public static void RegisterReceivedItemInHoldTracker(
            Pawn receiver,
            Thing itemBeforeOrAfter,
            int existingCountBeforeAdd,
            int addedCount,
            bool equippedAsPrimary)
        {
            if (NotifyHoldTrackerItemMethod == null || receiver == null || itemBeforeOrAfter == null || addedCount < 1)
            {
                return;
            }

            if (IsCEMagazine(itemBeforeOrAfter))
            {
                return;
            }

            try
            {
                ThingDef def = itemBeforeOrAfter.def;
                int priorRecCount = 0;

                if (GetHoldRecordsMethod != null && HoldRecordCountField != null)
                {
                    IList preRecords = GetHoldRecordsMethod.Invoke(null, new object[] { receiver }) as IList;
                    object preRec = FindHoldRecord(preRecords, def);
                    if (preRec != null && HoldRecordCountField.GetValue(preRec) is int c)
                    {
                        priorRecCount = c;
                    }
                }

                NotifyHoldTrackerItemMethod.Invoke(null, new object[] { receiver, itemBeforeOrAfter, addedCount });

                if (GetHoldRecordsMethod != null && HoldRecordCountField != null)
                {
                    IList postRecords = GetHoldRecordsMethod.Invoke(null, new object[] { receiver }) as IList;
                    object postRec = FindHoldRecord(postRecords, def);
                    if (postRec != null)
                    {
                        int targetCount = Math.Max(existingCountBeforeAdd + addedCount, priorRecCount + addedCount);
                        HoldRecordCountField.SetValue(postRec, targetCount);

                        if (HoldRecordPickedUpField != null)
                        {
                            bool hasInInventory = (receiver.inventory?.innerContainer?.TotalStackCountOfDef(def) ?? 0) > 0;
                            if (hasInInventory)
                            {
                                HoldRecordPickedUpField.SetValue(postRec, true);
                            }
                            else if (!equippedAsPrimary)
                            {
                                HoldRecordPickedUpField.SetValue(postRec, true);
                            }
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Log.WarningOnce($"[ThrowItem] Failed to register received item in CE Utility_HoldTracker: {ex.Message}", 73910424);
            }
        }
    }
}

using System;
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
        /// Notifies CE's HoldTracker that the receiver was intentionally given this item,
        /// preventing undrafted pawns with a CE Loadout from immediately dropping non-loadout items.
        /// Skips CE-MagazineFed magazines because CE-MagazineFed manages magazine HoldTracker protection itself.
        /// </summary>
        public static void NotifyHoldTrackerItem(Pawn receiver, Thing item, int count)
        {
            if (NotifyHoldTrackerItemMethod == null || receiver == null || item == null || count < 1)
            {
                return;
            }

            if (IsCEMagazine(item))
            {
                return;
            }

            try
            {
                NotifyHoldTrackerItemMethod.Invoke(null, new object[] { receiver, item, count });
            }
            catch (Exception ex)
            {
                Log.WarningOnce($"[ThrowItem] Failed to invoke CE Utility_HoldTracker.Notify_HoldTrackerItem: {ex.Message}", 73910424);
            }
        }
    }
}

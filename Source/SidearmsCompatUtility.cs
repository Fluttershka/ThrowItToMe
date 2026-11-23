using System;
using System.Reflection;
using HarmonyLib;
using Verse;

namespace ThrowItem
{
    /// <summary>
    /// Soft compatibility bridge for Simple Sidearms (petetimessix.simplesidearms),
    /// using cached reflection with zero hard dependencies.
    /// </summary>
    [StaticConstructorOnStartup]
    public static class SidearmsCompatUtility
    {
        private static readonly Type CompSidearmMemoryType;
        private static readonly MethodInfo GetMemoryCompForPawnMethod;
        private static readonly MethodInfo InformOfDroppedSidearmMethod;
        private static readonly MethodInfo InformOfAddedPrimaryMethod;
        private static readonly MethodInfo InformOfAddedSidearmMethod;
        private static readonly MethodInfo UnsetUnarmedAsForcedMethod;

        public static bool IsSimpleSidearmsActive => CompSidearmMemoryType != null;

        static SidearmsCompatUtility()
        {
            CompSidearmMemoryType = AccessTools.TypeByName("SimpleSidearms.rimworld.CompSidearmMemory");
            if (CompSidearmMemoryType != null)
            {
                GetMemoryCompForPawnMethod = AccessTools.Method(
                    CompSidearmMemoryType,
                    "GetMemoryCompForPawn",
                    new[] { typeof(Pawn), typeof(bool) });

                InformOfDroppedSidearmMethod = AccessTools.Method(
                    CompSidearmMemoryType,
                    "InformOfDroppedSidearm",
                    new[] { typeof(Thing), typeof(bool) });

                InformOfAddedPrimaryMethod = AccessTools.Method(
                    CompSidearmMemoryType,
                    "InformOfAddedPrimary",
                    new[] { typeof(Thing) });

                InformOfAddedSidearmMethod = AccessTools.Method(
                    CompSidearmMemoryType,
                    "InformOfAddedSidearm",
                    new[] { typeof(Thing) });

                UnsetUnarmedAsForcedMethod = AccessTools.Method(
                    CompSidearmMemoryType,
                    "UnsetUnarmedAsForced",
                    new[] { typeof(bool) });
            }
        }

        private static object GetMemory(Pawn pawn, bool fillExistingIfCreating = false)
        {
            if (GetMemoryCompForPawnMethod == null || pawn == null)
            {
                return null;
            }

            try
            {
                return GetMemoryCompForPawnMethod.Invoke(null, new object[] { pawn, fillExistingIfCreating });
            }
            catch (Exception ex)
            {
                Log.WarningOnce($"[ThrowItem] Failed to get SimpleSidearms CompSidearmMemory: {ex.Message}", 73910501);
                return null;
            }
        }

        /// <summary>
        /// Informs Simple Sidearms that the thrower intentionally gave away / dropped this weapon,
        /// preventing the thrower from running to retrieve it from the receiver or ground.
        /// </summary>
        public static void InformOfDroppedSidearm(Pawn thrower, Thing weapon, bool intentional = true)
        {
            if (InformOfDroppedSidearmMethod == null || thrower == null || weapon == null || !weapon.def.IsWeapon)
            {
                return;
            }

            object memory = GetMemory(thrower, fillExistingIfCreating: false);
            if (memory == null)
            {
                return;
            }

            try
            {
                InformOfDroppedSidearmMethod.Invoke(memory, new object[] { weapon, intentional });
            }
            catch (Exception ex)
            {
                Log.WarningOnce($"[ThrowItem] Failed to invoke SimpleSidearms InformOfDroppedSidearm: {ex.Message}", 73910502);
            }
        }

        /// <summary>
        /// Informs Simple Sidearms that the receiver caught and equipped this weapon as their primary weapon,
        /// and clears forced-unarmed state so Simple Sidearms does not immediately unequip it.
        /// </summary>
        public static void InformOfAddedPrimary(Pawn receiver, Thing weapon)
        {
            if (InformOfAddedPrimaryMethod == null || receiver == null || weapon == null || !weapon.def.IsWeapon)
            {
                return;
            }

            object memory = GetMemory(receiver, fillExistingIfCreating: true);
            if (memory == null)
            {
                return;
            }

            try
            {
                if (UnsetUnarmedAsForcedMethod != null)
                {
                    UnsetUnarmedAsForcedMethod.Invoke(memory, new object[] { false });
                    UnsetUnarmedAsForcedMethod.Invoke(memory, new object[] { true });
                }

                InformOfAddedPrimaryMethod.Invoke(memory, new object[] { weapon });
            }
            catch (Exception ex)
            {
                Log.WarningOnce($"[ThrowItem] Failed to invoke SimpleSidearms InformOfAddedPrimary: {ex.Message}", 73910503);
            }
        }

        /// <summary>
        /// Informs Simple Sidearms that the receiver caught a weapon into their inventory as a sidearm.
        /// </summary>
        public static void InformOfAddedSidearm(Pawn receiver, Thing weapon)
        {
            if (InformOfAddedSidearmMethod == null || receiver == null || weapon == null || !weapon.def.IsWeapon)
            {
                return;
            }

            object memory = GetMemory(receiver, fillExistingIfCreating: true);
            if (memory == null)
            {
                return;
            }

            try
            {
                InformOfAddedSidearmMethod.Invoke(memory, new object[] { weapon });
            }
            catch (Exception ex)
            {
                Log.WarningOnce($"[ThrowItem] Failed to invoke SimpleSidearms InformOfAddedSidearm: {ex.Message}", 73910504);
            }
        }
    }
}

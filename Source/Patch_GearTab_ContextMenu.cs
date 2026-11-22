using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace ThrowItem
{
    public static class FloatMenuAppendUtility
    {
        private static readonly FieldInfo FloatMenuOptionsField =
            AccessTools.Field(typeof(FloatMenu), "options");

        private static readonly MethodInfo SetInitialSizeAndPositionMethod =
            AccessTools.Method(typeof(FloatMenu), "SetInitialSizeAndPosition");

        public static bool TryAppendOption(FloatMenu menu, FloatMenuOption option)
        {
            if (menu == null || option == null || FloatMenuOptionsField == null)
            {
                return false;
            }

            if (FloatMenuOptionsField.GetValue(menu) is not List<FloatMenuOption> options)
            {
                return false;
            }

            for (int i = 0; i < options.Count; i++)
            {
                if (options[i] != null && options[i].Label == option.Label)
                {
                    return false;
                }
            }

            options.Add(option);
            SetInitialSizeAndPositionMethod?.Invoke(menu, null);
            return true;
        }
    }

    /// <summary>
    /// Adds "Throw to nearby pawn..." to the right-click context menu of inventory items in the vanilla Gear tab.
    /// If another mod already opened a FloatMenu on right-click, appends to that menu; otherwise opens a new FloatMenu.
    /// </summary>
    [HarmonyPatch(typeof(ITab_Pawn_Gear), "DrawThingRow")]
    public static class Patch_VanillaGearTab_DrawThingRow
    {
        private static readonly MethodInfo SelPawnGetter =
            AccessTools.PropertyGetter(typeof(ITab_Pawn_Gear), "SelPawnForGear");

        private static readonly MethodInfo CanControlGetter =
            AccessTools.PropertyGetter(typeof(ITab_Pawn_Gear), "CanControl");

        public struct RowState
        {
            public float StartY;
            public FloatMenu PreviousFloatMenu;
        }

        [HarmonyPrefix]
        public static void Prefix(ref float y, out RowState __state)
        {
            __state = new RowState
            {
                StartY = y,
                PreviousFloatMenu = Find.WindowStack?.FloatMenu
            };
        }

        [HarmonyPostfix]
        [HarmonyPriority(Priority.Last)]
        public static void Postfix(ITab_Pawn_Gear __instance, ref float y, float width, Thing thing, bool inventory, RowState __state)
        {
            if (!inventory || thing == null || __instance == null)
            {
                return;
            }

            bool canControl = CanControlGetter != null && (bool)CanControlGetter.Invoke(__instance, null);
            if (!canControl)
            {
                return;
            }

            Pawn pawn = SelPawnGetter?.Invoke(__instance, null) as Pawn;
            if (pawn == null || !pawn.Spawned || !pawn.IsColonistPlayerControlled || !ThrowUtility.IsInPawnInventory(pawn, thing))
            {
                return;
            }

            FloatMenu currentMenu = Find.WindowStack?.FloatMenu;
            if (currentMenu != null && currentMenu != __state.PreviousFloatMenu)
            {
                FloatMenuOption opt = ThrowUtility.BuildGearContextMenuOption(pawn, thing);
                FloatMenuAppendUtility.TryAppendOption(currentMenu, opt);
                return;
            }

            float rowHeight = Mathf.Max(28f, y - __state.StartY);
            Rect rowRect = new Rect(0f, __state.StartY, width, rowHeight);

            Event curEvent = Event.current;
            if (curEvent != null && curEvent.type == EventType.MouseDown && curEvent.button == 1 && Mouse.IsOver(rowRect))
            {
                FloatMenuOption opt = ThrowUtility.BuildGearContextMenuOption(pawn, thing);
                if (opt != null)
                {
                    curEvent.Use();
                    Find.WindowStack.Add(new FloatMenu(new List<FloatMenuOption> { opt }));
                }
            }
        }
    }

    /// <summary>
    /// Soft compatibility patch for Nice Inventory Tab (andromeda.niceinventorytab),
    /// appending "Throw to nearby pawn..." directly into its inventory item right-click context menu.
    /// </summary>
    public static class Patch_NiceInventoryTab_ContextMenu
    {
        private static FieldInfo invItemThingField;
        private static FieldInfo invItemPawnField;

        private static FieldInfo eqItemThingField;
        private static FieldInfo eqItemPawnField;
        private static FieldInfo eqItemIsInventoryField;

        public static void ApplyPatches(Harmony harmony)
        {
            Type invItemType = AccessTools.TypeByName("NiceInventoryTab.InventoryItem");
            if (invItemType != null)
            {
                invItemThingField = AccessTools.Field(invItemType, "Item");
                invItemPawnField = AccessTools.Field(invItemType, "pawn");

                MethodInfo openMenuMethod = AccessTools.Method(invItemType, "OpenContextMenu");
                if (openMenuMethod != null && invItemThingField != null && invItemPawnField != null)
                {
                    harmony.Patch(
                        openMenuMethod,
                        prefix: new HarmonyMethod(typeof(Patch_NiceInventoryTab_ContextMenu), nameof(InventoryItem_OpenContextMenu_Prefix)),
                        postfix: new HarmonyMethod(typeof(Patch_NiceInventoryTab_ContextMenu), nameof(InventoryItem_OpenContextMenu_Postfix)));
                }
            }

            Type eqItemType = AccessTools.TypeByName("NiceInventoryTab.EquippedItem");
            if (eqItemType != null)
            {
                eqItemThingField = AccessTools.Field(eqItemType, "Item");
                eqItemPawnField = AccessTools.Field(eqItemType, "pawn");
                eqItemIsInventoryField = AccessTools.Field(eqItemType, "Inventory");

                MethodInfo drawMethod = AccessTools.Method(eqItemType, "Draw");
                if (drawMethod != null && eqItemThingField != null && eqItemPawnField != null && eqItemIsInventoryField != null)
                {
                    harmony.Patch(
                        drawMethod,
                        prefix: new HarmonyMethod(typeof(Patch_NiceInventoryTab_ContextMenu), nameof(EquippedItem_Draw_Prefix)),
                        postfix: new HarmonyMethod(typeof(Patch_NiceInventoryTab_ContextMenu), nameof(EquippedItem_Draw_Postfix)));
                }
            }
        }

        private static void InventoryItem_OpenContextMenu_Prefix(out FloatMenu __state)
        {
            __state = Find.WindowStack?.FloatMenu;
        }

        private static void InventoryItem_OpenContextMenu_Postfix(object __instance, FloatMenu __state)
        {
            FloatMenu currentMenu = Find.WindowStack?.FloatMenu;
            if (currentMenu == null || currentMenu == __state || __instance == null)
            {
                return;
            }

            Pawn pawn = invItemPawnField?.GetValue(__instance) as Pawn;
            Thing item = invItemThingField?.GetValue(__instance) as Thing;
            if (pawn == null || item == null || !pawn.Spawned || !pawn.IsColonistPlayerControlled)
            {
                return;
            }

            FloatMenuOption opt = ThrowUtility.BuildGearContextMenuOption(pawn, item);
            FloatMenuAppendUtility.TryAppendOption(currentMenu, opt);
        }

        private static void EquippedItem_Draw_Prefix(out FloatMenu __state)
        {
            __state = Find.WindowStack?.FloatMenu;
        }

        private static void EquippedItem_Draw_Postfix(object __instance, FloatMenu __state)
        {
            FloatMenu currentMenu = Find.WindowStack?.FloatMenu;
            if (currentMenu == null || currentMenu == __state || __instance == null)
            {
                return;
            }

            bool isInventory = eqItemIsInventoryField != null && (bool)eqItemIsInventoryField.GetValue(__instance);
            if (!isInventory)
            {
                return;
            }

            Pawn pawn = eqItemPawnField?.GetValue(__instance) as Pawn;
            Thing item = eqItemThingField?.GetValue(__instance) as Thing;
            if (pawn == null || item == null || !pawn.Spawned || !pawn.IsColonistPlayerControlled)
            {
                return;
            }

            FloatMenuOption opt = ThrowUtility.BuildGearContextMenuOption(pawn, item);
            FloatMenuAppendUtility.TryAppendOption(currentMenu, opt);
        }
    }
}

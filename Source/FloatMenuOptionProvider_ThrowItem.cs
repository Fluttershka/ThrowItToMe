using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace ThrowItem
{
    public class FloatMenuOptionProvider_ThrowItem : FloatMenuOptionProvider
    {
        protected override bool Drafted => true;
        protected override bool Undrafted => true;
        protected override bool Multiselect => false;
        protected override bool RequiresManipulation => true;
        protected override bool CanSelfTarget => false;

        public override bool SelectedPawnValid(Pawn pawn, FloatMenuContext context)
        {
            if (!base.SelectedPawnValid(pawn, context))
            {
                return false;
            }

            return pawn.IsColonistPlayerControlled && ThrowUtility.HasAnyInventoryItems(pawn);
        }

        public override bool TargetPawnValid(Pawn pawn, FloatMenuContext context)
        {
            if (!base.TargetPawnValid(pawn, context))
            {
                return false;
            }

            Pawn thrower = context.FirstSelectedPawn;
            if (thrower == null || pawn == thrower || pawn.Dead)
            {
                return false;
            }

            if (pawn.HostileTo(thrower))
            {
                return false;
            }

            return true;
        }

        public override IEnumerable<FloatMenuOption> GetOptionsFor(Pawn clickedPawn, FloatMenuContext context)
        {
            Pawn thrower = context.FirstSelectedPawn;
            if (thrower == null || clickedPawn == null || clickedPawn == thrower)
            {
                yield break;
            }

            if (!ThrowUtility.HasAnyInventoryItems(thrower))
            {
                yield break;
            }

            if (!ThrowUtility.CanThrowToTarget(thrower, clickedPawn, out string failReason, out _))
            {
                yield return new FloatMenuOption(
                    "ThrowItem_Menu_ThrowToPawnDisabled".Translate(clickedPawn.LabelShortCap, failReason),
                    null);
                yield break;
            }

            // Collect throwable items to see if we can offer a quick one-click option
            Thing singleThrowableItem = null;
            int throwableItemTypes = 0;
            int totalInventoryItems = 0;

            foreach (Thing item in thrower.inventory.innerContainer)
            {
                if (item == null || item.Destroyed)
                {
                    continue;
                }

                totalInventoryItems++;
                if (ThrowUtility.GetMaxThrowableCount(thrower, item, out _) > 0)
                {
                    throwableItemTypes++;
                    singleThrowableItem = item;
                }
            }

            if (totalInventoryItems == 0)
            {
                yield break;
            }

            if (throwableItemTypes == 0)
            {
                yield return new FloatMenuOption(
                    "ThrowItem_Menu_ThrowToPawnDisabled".Translate(
                        clickedPawn.LabelShortCap,
                        "ThrowItem_Menu_NoThrowableItems".Translate()),
                    null);
                yield break;
            }

            // Quick one-click option when the thrower only carries one throwable item type
            if (throwableItemTypes == 1 && singleThrowableItem != null)
            {
                Thing itemToThrow = singleThrowableItem;
                int maxCount = ThrowUtility.GetMaxThrowableCount(thrower, itemToThrow, out _);
                string itemDisplay = maxCount == 1
                    ? ThrowUtility.FormatThingWithCount(itemToThrow, 1)
                    : itemToThrow.LabelNoCount;

                yield return new FloatMenuOption(
                    "ThrowItem_Menu_ThrowSpecificToPawn".Translate(itemDisplay, clickedPawn.LabelShortCap),
                    () => ThrowUtility.ChooseCountThen(thrower, itemToThrow, count =>
                        ThrowUtility.OrderThrowJob(thrower, clickedPawn, itemToThrow, count)),
                    itemToThrow,
                    Color.white);
                yield break;
            }

            // Otherwise open an item-selection menu
            yield return new FloatMenuOption(
                "ThrowItem_Menu_ThrowToPawn".Translate(clickedPawn.LabelShortCap),
                () => ThrowUtility.OpenItemPickerForTarget(thrower, clickedPawn));
        }
    }
}

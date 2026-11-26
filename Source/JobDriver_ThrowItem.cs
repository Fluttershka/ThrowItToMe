using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace ThrowItem
{
    public class JobDriver_ThrowItem : JobDriver
    {
        private const TargetIndex TargetPawnInd = TargetIndex.A;
        private const TargetIndex ItemInd = TargetIndex.B;
        private const int ThrowWindupTicks = 12;

        private Pawn TargetPawn => job.GetTarget(TargetPawnInd).Pawn;
        private Thing ItemToThrow => job.GetTarget(ItemInd).Thing;

        public override string GetReport()
        {
            Thing item = ItemToThrow;
            Pawn target = TargetPawn;
            if (item != null && target != null)
            {
                int cnt = ThrowUtility.IsEquippedWeapon(pawn, item)
                    ? 1
                    : Mathf.Clamp(job.count > 0 ? job.count : 1, 1, Mathf.Max(1, item.stackCount));
                return "ThrowItem_JobReport".Translate(
                    ThrowUtility.FormatThingWithCount(item, cnt),
                    target.LabelShortCap);
            }

            return base.GetReport();
        }

        public override bool TryMakePreToilReservations(bool errorOnFailed)
        {
            // Do not reserve the target pawn (avoid interrupting what the receiver is doing)
            // and the thrown item is already carried or equipped by the thrower.
            return true;
        }

        protected override IEnumerable<Toil> MakeNewToils()
        {
            this.FailOn(() => !ThrowUtility.CanThrowerThrow(pawn, out _));
            this.FailOn(() => TargetPawn == null || !TargetPawn.Spawned || TargetPawn.Map != pawn.Map || TargetPawn.Dead);
            this.FailOn(() => !ThrowUtility.IsThrowableSourceOnPawn(pawn, ItemToThrow));

            // Brief windup facing the target pawn
            Toil windup = Toils_General.Wait(ThrowWindupTicks, TargetPawnInd);
            windup.handlingFacing = true;
            yield return windup;

            // Validate again right before releasing the throw
            yield return Toils_General.DoAtomic(() =>
            {
                Pawn target = TargetPawn;
                Thing item = ItemToThrow;

                if (!ThrowUtility.CanThrowToTarget(pawn, target, out string targetFail, out bool isOverWall))
                {
                    Messages.Message(
                        "ThrowItem_Msg_Cancelled".Translate(pawn.LabelShortCap, item.LabelShort, target.LabelShortCap, targetFail),
                        pawn,
                        MessageTypeDefOf.RejectInput,
                        historical: false);
                    return;
                }

                int maxAllowed = ThrowUtility.GetMaxThrowableCount(pawn, item, out string itemFail);
                if (maxAllowed <= 0)
                {
                    Messages.Message(
                        "ThrowItem_Msg_Cancelled".Translate(pawn.LabelShortCap, item.LabelShort, target.LabelShortCap, itemFail),
                        pawn,
                        MessageTypeDefOf.RejectInput,
                        historical: false);
                    return;
                }

                Thing thrownStack;
                if (ThrowUtility.IsEquippedWeapon(pawn, item) && item is ThingWithComps equippedWeapon)
                {
                    // Notify Simple Sidearms that this weapon is intentionally being given away
                    SidearmsCompatUtility.InformOfDroppedSidearm(pawn, equippedWeapon, intentional: true);

                    // Properly unequip via Pawn_EquipmentTracker so all vanilla/mod removal hooks fire
                    pawn.equipment.Remove(equippedWeapon);

                    // Sanitize owner-specific CE-MagazineFed references while keeping loaded magazine/rounds intact
                    CECompatUtility.OnWeaponThrownFromOwner(equippedWeapon);

                    thrownStack = equippedWeapon;
                }
                else
                {
                    int requestedCount = job.count > 0 ? job.count : 1;
                    int actualCount = Mathf.Clamp(requestedCount, 1, Mathf.Min(maxAllowed, item.stackCount));

                    // If throwing an entire weapon stack out of inventory (e.g. a Simple Sidearms sidearm),
                    // inform Simple Sidearms so the thrower does not try to re-acquire it
                    if (item.def.IsWeapon && actualCount >= item.stackCount)
                    {
                        SidearmsCompatUtility.InformOfDroppedSidearm(pawn, item, intentional: true);
                        CECompatUtility.OnWeaponThrownFromOwner(item);
                    }

                    thrownStack = item.SplitOff(actualCount);
                    if (thrownStack == null)
                    {
                        return;
                    }
                }

                CECompatUtility.UpdateInventory(pawn);
                Thing_ThrownItem.Launch(pawn, target, thrownStack, isOverWall);
            });
        }
    }
}

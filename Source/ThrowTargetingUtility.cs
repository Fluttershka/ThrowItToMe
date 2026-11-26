using RimWorld;
using UnityEngine;
using Verse;

namespace ThrowItem
{
    public static class ThrowTargetingUtility
    {
        public static void BeginTargetingPawn(Pawn thrower, Thing item, int count)
        {
            if (thrower == null || !thrower.Spawned || item == null || count < 1)
            {
                return;
            }

            TargetingParameters targetParams = new TargetingParameters
            {
                canTargetPawns = true,
                canTargetHumans = true,
                canTargetAnimals = true,
                canTargetMechs = true,
                canTargetSelf = false,
                canTargetBuildings = false,
                canTargetItems = false,
                canTargetLocations = false,
                neverTargetHostileFaction = true,
                mustBeSelectable = true
            };

            string itemLabel = ThrowUtility.FormatThingWithCount(item, count);

            Find.Targeter.BeginTargeting(
                targetParams,
                action: target =>
                {
                    Pawn targetPawn = target.Pawn;
                    if (targetPawn == null)
                    {
                        return;
                    }

                    if (!ThrowUtility.CanThrowToTarget(thrower, targetPawn, out string failReason, out _))
                    {
                        Messages.Message(failReason, targetPawn, MessageTypeDefOf.RejectInput, historical: false);
                        return;
                    }

                    ThrowUtility.OrderThrowJob(thrower, targetPawn, item, count);
                },
                highlightAction: target =>
                {
                    if (!target.IsValid || target.Pawn == null)
                    {
                        return;
                    }

                    Pawn hoveredPawn = target.Pawn;
                    bool valid = ThrowUtility.CanThrowToTarget(thrower, hoveredPawn, out _, out bool isOverWall);
                    GenDraw.DrawTargetHighlight(target);

                    SimpleColor lineColor = !valid
                        ? SimpleColor.Red
                        : (isOverWall ? SimpleColor.Yellow : SimpleColor.Green);

                    GenDraw.DrawLineBetween(thrower.TrueCenter(), hoveredPawn.TrueCenter(), lineColor);
                },
                targetValidator: target =>
                {
                    if (!target.IsValid || target.Pawn == null)
                    {
                        return false;
                    }

                    return ThrowUtility.CanThrowToTarget(thrower, target.Pawn, out _, out _);
                },
                caster: thrower,
                actionWhenFinished: null,
                mouseAttachment: null,
                playSoundOnAction: true,
                onGuiAction: target =>
                {
                    float maxRange = ThrowUtility.GetMaxThrowRange(thrower);
                    if (target.IsValid && target.Pawn != null)
                    {
                        Pawn hoveredPawn = target.Pawn;
                        if (ThrowUtility.CanThrowToTarget(thrower, hoveredPawn, out string failReason, out bool isOverWall))
                        {
                            float dist = thrower.Position.DistanceTo(hoveredPawn.Position);
                            string key = isOverWall ? "ThrowItem_Target_ValidOverWall" : "ThrowItem_Target_Valid";
                            Color color = isOverWall ? new Color(1f, 0.9f, 0.45f) : new Color(0.65f, 1f, 0.65f);
                            Widgets.MouseAttachedLabel(
                                key.Translate(itemLabel, hoveredPawn.LabelShortCap, dist.ToString("0.0")),
                                colorOverride: color);
                        }
                        else
                        {
                            Widgets.MouseAttachedLabel(
                                "ThrowItem_Target_Invalid".Translate(failReason),
                                colorOverride: new Color(1f, 0.55f, 0.55f));
                        }
                    }
                    else
                    {
                        Widgets.MouseAttachedLabel(
                            "ThrowItem_Target_Prompt".Translate(itemLabel, maxRange.ToString("0.0")));
                    }
                },
                onUpdateAction: _ =>
                {
                    if (!ThrowUtility.CanThrowerThrow(thrower, out string _)
                        || !ThrowUtility.IsThrowableSourceOnPawn(thrower, item)
                        || thrower.Map != Find.CurrentMap)
                    {
                        Find.Targeter.StopTargeting();
                        return;
                    }

                    if (thrower.Spawned)
                    {
                        float maxRange = ThrowUtility.GetMaxThrowRange(thrower);
                        GenDraw.DrawRadiusRing(thrower.Position, maxRange);
                    }
                });
        }
    }
}

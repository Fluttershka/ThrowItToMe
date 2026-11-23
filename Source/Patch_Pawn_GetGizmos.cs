using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;
using Verse;

namespace ThrowItem
{
    [StaticConstructorOnStartup]
    [HarmonyPatch(typeof(Pawn), nameof(Pawn.GetGizmos))]
    public static class Patch_Pawn_GetGizmos
    {
        private static readonly Texture2D ThrowIcon = ContentFinder<Texture2D>.Get("UI/Commands/ThrowItem", reportFailure: false);

        public static IEnumerable<Gizmo> Postfix(IEnumerable<Gizmo> gizmos, Pawn __instance)
        {
            foreach (Gizmo g in gizmos)
            {
                yield return g;
            }

            if (!ThrowUtility.Settings.showGizmoButton)
            {
                yield break;
            }

            if (__instance == null
                || !__instance.Spawned
                || !__instance.IsColonistPlayerControlled
                || !ThrowUtility.HasAnyThrowableSources(__instance))
            {
                yield break;
            }

            int shootingLevel = ThrowUtility.GetShootingLevel(__instance);
            float maxRange = ThrowUtility.GetMaxThrowRange(__instance);

            Command_Action cmd = new Command_Action
            {
                defaultLabel = "ThrowItem_GizmoLabel".Translate(),
                defaultDesc = "ThrowItem_GizmoDesc".Translate(
                    maxRange.ToString("0.0"),
                    shootingLevel,
                    ThrowUtility.Settings.maxThrowWeight.ToString("0.##"),
                    ThrowUtility.Settings.maxThrowCount),
                icon = ThrowIcon ?? BaseContent.BadTex,
                action = () => ThrowUtility.OpenItemPickerForTargeting(__instance)
            };

            if (!ThrowUtility.CanThrowerThrow(__instance, out string failReason))
            {
                cmd.Disable(failReason);
            }

            yield return cmd;
        }
    }
}

using System.Reflection;
using HarmonyLib;
using Verse;

namespace ThrowItem
{
    [StaticConstructorOnStartup]
    public static class HarmonyInit
    {
        static HarmonyInit()
        {
            Harmony harmony = new Harmony("kuwah.throwitem");
            harmony.PatchAll(Assembly.GetExecutingAssembly());
            Patch_NiceInventoryTab_ContextMenu.ApplyPatches(harmony);
        }
    }
}

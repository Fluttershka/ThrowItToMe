using RimWorld;
using Verse;

namespace ThrowItem
{
    [DefOf]
    public static class ThrowItemDefOf
    {
        public static JobDef ThrowItem_ThrowToPawn;
        public static ThingDef ThrowItem_ThrownItem;

        static ThrowItemDefOf()
        {
            DefOfHelper.EnsureInitializedInCtor(typeof(ThrowItemDefOf));
        }
    }
}

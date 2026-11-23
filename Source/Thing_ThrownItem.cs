using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.Sound;

namespace ThrowItem
{
    [StaticConstructorOnStartup]
    public class Thing_ThrownItem : Thing, IThingHolder
    {
        private static readonly Material ShadowMaterial = LoadShadowMaterial();

        private static Material LoadShadowMaterial()
        {
            Texture2D tex = ContentFinder<Texture2D>.Get("Things/Skyfaller/SkyfallerShadowCircle", reportFailure: false);
            return tex != null ? MaterialPool.MatFrom(tex, ShaderDatabase.Transparent, new Color(1f, 1f, 1f, 0.65f)) : null;
        }

        private ThingOwner<Thing> innerContainer;
        private Vector3 origin;
        private Vector3 destination;
        private Pawn targetPawn;
        private int totalFlightTicks = 1;
        private int ticksElapsed;
        private bool isOverWall;
        private bool hasArrived;

        public Thing HeldThing => innerContainer != null && innerContainer.Count > 0 ? innerContainer[0] : null;

        public override int UpdateRateTicks => 1;

        public override Vector3 DrawPos => GetCurrentGroundPos();

        public Thing_ThrownItem()
        {
            innerContainer = new ThingOwner<Thing>(this, oneStackOnly: true, LookMode.Deep);
        }

        public static Thing_ThrownItem Launch(Pawn thrower, Pawn target, Thing item, bool overWall)
        {
            Map map = thrower.Map;
            Thing_ThrownItem flying = (Thing_ThrownItem)ThingMaker.MakeThing(ThrowItemDefOf.ThrowItem_ThrownItem);

            flying.origin = thrower.DrawPos;
            flying.origin.y = AltitudeLayer.Projectile.AltitudeFor();
            flying.targetPawn = target;
            flying.destination = target.DrawPos;
            flying.destination.y = AltitudeLayer.Projectile.AltitudeFor();
            flying.isOverWall = overWall;
            flying.ticksElapsed = 0;

            float dist = Vector3.Distance(
                new Vector3(flying.origin.x, 0f, flying.origin.z),
                new Vector3(flying.destination.x, 0f, flying.destination.z));

            float speed = Mathf.Max(4f, ThrowUtility.Settings.throwSpeed);
            float flightSeconds = dist / speed;
            if (overWall)
            {
                flightSeconds *= 1.25f;
            }

            flying.totalFlightTicks = Mathf.Max(6, Mathf.RoundToInt(flightSeconds * 60f));

            if (item.holdingOwner != null)
            {
                item.holdingOwner.Remove(item);
            }

            flying.innerContainer.TryAdd(item, canMergeWithExistingStacks: false);
            GenSpawn.Spawn(flying, thrower.Position, map, WipeMode.Vanish);

            SoundDefOf.Standard_Drop.PlayOneShot(new TargetInfo(thrower.Position, map));
            return flying;
        }

        public void GetChildHolders(List<IThingHolder> outChildren)
        {
            ThingOwnerUtility.AppendThingHoldersFromThings(outChildren, GetDirectlyHeldThings());
        }

        public ThingOwner GetDirectlyHeldThings()
        {
            return innerContainer;
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Deep.Look(ref innerContainer, "innerContainer", this, true, LookMode.Deep);
            Scribe_Values.Look(ref origin, "origin");
            Scribe_Values.Look(ref destination, "destination");
            Scribe_References.Look(ref targetPawn, "targetPawn");
            Scribe_Values.Look(ref totalFlightTicks, "totalFlightTicks", 1);
            Scribe_Values.Look(ref ticksElapsed, "ticksElapsed", 0);
            Scribe_Values.Look(ref isOverWall, "isOverWall", false);
            Scribe_Values.Look(ref hasArrived, "hasArrived", false);
        }

        protected override void TickInterval(int delta)
        {
            base.TickInterval(delta);

            if (hasArrived || Destroyed)
            {
                return;
            }

            // Track moving receiver while still on the same map
            if (targetPawn != null && targetPawn.Spawned && targetPawn.Map == Map && !targetPawn.Dead)
            {
                Vector3 targetDrawPos = targetPawn.DrawPos;
                destination = new Vector3(targetDrawPos.x, AltitudeLayer.Projectile.AltitudeFor(), targetDrawPos.z);
            }

            ticksElapsed += delta;

            // Keep map cell updated so culling / offscreen rendering tracks properly
            IntVec3 currentCell = GetCurrentGroundPos().ToIntVec3();
            if (currentCell.InBounds(Map) && currentCell != Position)
            {
                Position = currentCell;
            }

            if (ticksElapsed >= totalFlightTicks)
            {
                Arrive();
            }
        }

        private float FlightProgress => Mathf.Clamp01((float)ticksElapsed / Mathf.Max(1, totalFlightTicks));

        private Vector3 GetCurrentGroundPos()
        {
            return Vector3.Lerp(origin, destination, FlightProgress);
        }

        private float GetCurrentArcHeight()
        {
            float t = FlightProgress;
            float dist = Vector3.Distance(
                new Vector3(origin.x, 0f, origin.z),
                new Vector3(destination.x, 0f, destination.z));

            float peak = isOverWall
                ? 2.2f + dist * 0.18f
                : 0.65f + dist * 0.10f;

            return 4f * t * (1f - t) * peak;
        }

        protected override void DrawAt(Vector3 drawLoc, bool flip = false)
        {
            Thing item = HeldThing;
            if (item == null)
            {
                return;
            }

            Vector3 groundPos = GetCurrentGroundPos();
            float arcHeight = GetCurrentArcHeight();

            // Draw ground shadow
            if (ShadowMaterial != null)
            {
                float shadowScale = Mathf.Lerp(0.55f, 0.25f, Mathf.Clamp01(arcHeight / 3.5f));
                Vector3 shadowPos = new Vector3(groundPos.x, AltitudeLayer.Shadows.AltitudeFor(), groundPos.z);
                Matrix4x4 matrix = Matrix4x4.TRS(shadowPos, Quaternion.identity, new Vector3(shadowScale, 1f, shadowScale));
                Graphics.DrawMesh(MeshPool.plane10, matrix, ShadowMaterial, 0);
            }

            // Draw the thrown item itself along the parabolic arc
            float altitude = isOverWall
                ? AltitudeLayer.MoteOverheadLow.AltitudeFor()
                : AltitudeLayer.Projectile.AltitudeFor();

            Vector3 visualPos = new Vector3(groundPos.x, altitude, groundPos.z + arcHeight);
            item.DrawNowAt(visualPos, flip);
        }

        private void Arrive()
        {
            if (hasArrived)
            {
                return;
            }
            hasArrived = true;

            Map map = Map;
            Thing item = HeldThing;

            if (item != null && map != null)
            {
                string itemLabel = item.LabelShort;
                int itemCount = item.stackCount;
                innerContainer.Remove(item);

                // Reset owner-specific CE-MagazineFed metadata since the item has left its original owner
                CECompatUtility.ResetMagazinePlanIndex(item);
                CECompatUtility.OnWeaponThrownFromOwner(item);

                IntVec3 dropCell = targetPawn != null && targetPawn.Spawned && targetPawn.Map == map
                    ? targetPawn.Position
                    : destination.ToIntVec3();

                if (!dropCell.InBounds(map))
                {
                    dropCell = Position;
                }

                bool canReceivePawn = targetPawn != null
                    && targetPawn.Spawned
                    && targetPawn.Map == map
                    && !targetPawn.Dead
                    && !targetPawn.Downed;

                bool noCapacity = false;
                bool equippedAsPrimary = false;
                bool addedToInventory = false;

                if (canReceivePawn)
                {
                    noCapacity = !CECompatUtility.CanFitInInventory(targetPawn, item);
                    if (!noCapacity)
                    {
                        // If receiving a weapon while unarmed, automatically equip it when eligible
                        if (CanAutoEquipWeapon(targetPawn, item) && item is ThingWithComps weapon)
                        {
                            targetPawn.equipment.AddEquipment(weapon);
                            equippedAsPrimary = true;

                            CECompatUtility.UpdateInventory(targetPawn);
                            CECompatUtility.NotifyHoldTrackerItem(targetPawn, weapon, itemCount);
                            SidearmsCompatUtility.InformOfAddedPrimary(targetPawn, weapon);
                        }
                        else if (targetPawn.inventory?.innerContainer != null)
                        {
                            addedToInventory = targetPawn.inventory.innerContainer.TryAdd(item, canMergeWithExistingStacks: true);
                            if (addedToInventory)
                            {
                                CECompatUtility.UpdateInventory(targetPawn);
                                CECompatUtility.NotifyHoldTrackerItem(targetPawn, item, itemCount);
                                if (item.def.IsWeapon)
                                {
                                    SidearmsCompatUtility.InformOfAddedSidearm(targetPawn, item);
                                }
                            }
                        }
                    }
                }

                if (equippedAsPrimary)
                {
                    SoundDef equipSound = item.def.soundInteract ?? SoundDefOf.Standard_Drop;
                    equipSound.PlayOneShot(new TargetInfo(targetPawn.Position, map));
                    MoteMaker.ThrowText(
                        targetPawn.DrawPos,
                        map,
                        "ThrowItem_Mote_CaughtAndEquipped".Translate(itemLabel),
                        new Color(0.55f, 0.95f, 1.0f),
                        2.2f);
                }
                else if (addedToInventory)
                {
                    SoundDefOf.Standard_Drop.PlayOneShot(new TargetInfo(targetPawn.Position, map));
                    MoteMaker.ThrowText(
                        targetPawn.DrawPos,
                        map,
                        "ThrowItem_Mote_Caught".Translate(itemLabel),
                        new Color(0.65f, 1f, 0.65f),
                        2.0f);
                }
                else
                {
                    GenPlace.TryPlaceThing(item, dropCell, map, ThingPlaceMode.Near);
                    SoundDefOf.Standard_Drop.PlayOneShot(new TargetInfo(dropCell, map));

                    string moteKey = noCapacity ? "ThrowItem_Mote_DroppedOverweight" : "ThrowItem_Mote_Dropped";
                    Vector3 motePos = targetPawn != null && targetPawn.Spawned && targetPawn.Map == map
                        ? targetPawn.DrawPos
                        : dropCell.ToVector3Shifted();
                    MoteMaker.ThrowText(
                        motePos,
                        map,
                        moteKey.Translate(itemLabel),
                        new Color(1f, 0.85f, 0.45f),
                        2.2f);
                }
            }

            if (!Destroyed)
            {
                Destroy(DestroyMode.Vanish);
            }
        }

        private static bool CanAutoEquipWeapon(Pawn receiver, Thing item)
        {
            if (receiver == null || item is not ThingWithComps weapon || !weapon.def.IsWeapon)
            {
                return false;
            }

            if (receiver.equipment == null || receiver.equipment.Primary != null)
            {
                return false;
            }

            if (receiver.InMentalState)
            {
                return false;
            }

            if (receiver.health?.capacities == null || !receiver.health.capacities.CapableOf(PawnCapacityDefOf.Manipulation))
            {
                return false;
            }

            // Respect vanilla equipment eligibility (biocoding, persona bond, ideology/role, genes, violence incapability, quest lodgers)
            if (!EquipmentUtility.CanEquip(weapon, receiver, out _, checkBonded: true))
            {
                return false;
            }

            // Do not auto-equip persona weapons that would silently force a permanent bond
            if (EquipmentUtility.AlreadyBondedToWeapon(weapon, receiver) == false
                && weapon.TryGetComp<CompBladelinkWeapon>() != null)
            {
                // If the weapon has a bladelink comp and is not yet bonded to this receiver, put in inventory instead of force-bonding
                CompBladelinkWeapon bladelink = weapon.TryGetComp<CompBladelinkWeapon>();
                if (bladelink.CodedPawn == null)
                {
                    return false;
                }
            }

            return true;
        }

        public override void Destroy(DestroyMode mode = DestroyMode.Vanish)
        {
            // Safety fallback: never lose held items if destroyed unexpectedly
            if (!hasArrived && innerContainer != null && innerContainer.Count > 0 && Map != null)
            {
                innerContainer.TryDropAll(Position, Map, ThingPlaceMode.Near);
            }

            base.Destroy(mode);
        }
    }
}

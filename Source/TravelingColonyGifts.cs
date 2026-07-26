using System.Collections.Generic;
using System.Text;
using RimWorld;
using Verse;

namespace TravelingColonies
{
    public static class TravelingColonyGifts
    {
        private struct GiftOption
        {
            public string DefName;
            public IntRange Count;

            public GiftOption(string defName, int min, int max)
            {
                DefName = defName;
                Count = new IntRange(min, max);
            }
        }

        private static readonly GiftOption[] GiftTable =
        {
            new GiftOption("Silver", 40, 180),
            new GiftOption("MedicineIndustrial", 2, 8),
            new GiftOption("MedicineHerbal", 4, 12),
            new GiftOption("MealSurvivalPack", 4, 14),
            new GiftOption("Pemmican", 15, 40),
            new GiftOption("ComponentIndustrial", 1, 5),
            new GiftOption("Steel", 20, 60),
            new GiftOption("WoodLog", 30, 80),
            new GiftOption("Cloth", 20, 50),
            new GiftOption("Beer", 4, 12),
            new GiftOption("Neutroamine", 5, 20),
            new GiftOption("Chocolate", 2, 8),
            new GiftOption("Chemfuel", 20, 50)
        };

        public static List<Thing> GiveCarriedGifts(Pawn pawn)
        {
            List<Thing> gifts = new List<Thing>();
            if (pawn?.inventory == null)
            {
                return gifts;
            }

            int giftStacks = Rand.RangeInclusive(1, 3);
            List<GiftOption> pool = new List<GiftOption>(GiftTable);
            for (int i = 0; i < giftStacks && pool.Count > 0; i++)
            {
                GiftOption option = pool.RandomElement();
                pool.Remove(option);

                ThingDef def = DefDatabase<ThingDef>.GetNamedSilentFail(option.DefName);
                if (def == null)
                {
                    continue;
                }

                Thing thing = ThingMaker.MakeThing(def);
                thing.stackCount = option.Count.RandomInRange;
                if (thing.stackCount > thing.def.stackLimit)
                {
                    thing.stackCount = thing.def.stackLimit;
                }

                if (pawn.inventory.innerContainer.TryAdd(thing, canMergeWithExistingStacks: false))
                {
                    gifts.Add(thing);
                }
                else
                {
                    thing.Destroy();
                }
            }

            return gifts;
        }

        public static void DeliverGiftsToColony(List<Pawn> pawns, List<Thing> gifts)
        {
            if (gifts == null || gifts.Count == 0)
            {
                return;
            }

            Map map = null;
            IntVec3 dropCell = IntVec3.Invalid;
            foreach (Pawn pawn in pawns)
            {
                if (pawn != null && pawn.Spawned)
                {
                    map = pawn.Map;
                    dropCell = pawn.Position;
                    break;
                }
            }

            if (map == null || !dropCell.IsValid)
            {
                return;
            }

            List<string> labels = new List<string>();
            foreach (Thing gift in gifts)
            {
                if (gift == null || gift.Destroyed)
                {
                    continue;
                }

                // Pull out of traveler inventory (or whatever holder) before placing.
                gift.holdingOwner?.Remove(gift);

                if (!gift.Spawned)
                {
                    if (!GenPlace.TryPlaceThing(gift, dropCell, map, ThingPlaceMode.Near))
                    {
                        continue;
                    }
                }

                labels.Add(gift.LabelCap);
            }

            if (labels.Count == 0)
            {
                return;
            }

            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < labels.Count; i++)
            {
                if (i > 0)
                {
                    sb.Append(", ");
                }

                sb.Append(labels[i]);
            }

            Messages.Message(
                "TravelingColonyGiftsReceived".Translate(sb.ToString()),
                new LookTargets(dropCell, map),
                MessageTypeDefOf.PositiveEvent);
        }
    }
}

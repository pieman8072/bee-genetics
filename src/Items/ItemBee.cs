using System.Text;
using Vintagestory.API.Common;
using Vintagestory.API.Config;
using Vintagestory.API.Datastructures;

namespace BeeGenetics
{
    /// <summary>
    /// A princess, drone or queen: <c>beegenetics:bee-{type}-{species}</c>. The genome lives in the stack's "genome"
    /// attribute; the code's species is always the genome's active species, so icons and names match the genes.
    /// Queens also carry their mate's genome ("mate") and how many cycles they have lived ("age").
    /// </summary>
    public class ItemBee : Item
    {
        public const string Princess = "princess", Drone = "drone", Queen = "queen";

        public string BeeType => Variant["type"];
        public string SpeciesVariant => Variant["species"];

        public static bool IsBee(ItemStack stack, string type = null)
        {
            return stack?.Collectible is ItemBee b && (type == null || b.BeeType == type);
        }

        public static Genome GetGenome(ItemStack stack)
        {
            if (stack?.Collectible is not ItemBee bee) return null;
            return Genome.FromTree(stack.Attributes.GetTreeAttribute("genome"), bee.SpeciesVariant);
        }

        public static Genome GetMate(ItemStack stack)
        {
            ITreeAttribute t = stack?.Attributes.GetTreeAttribute("mate");
            return t == null ? null : Genome.FromTree(t, GetGenome(stack)?.Species ?? "forest");
        }

        public static int GetAge(ItemStack stack) => stack?.Attributes.GetInt("age") ?? 0;

        public static void SetAge(ItemStack stack, int age) => stack.Attributes.SetInt("age", age);

        /// <summary>How many cycles this queen lives (before upgrades).</summary>
        public static int Lifespan(ItemStack stack)
        {
            Genome g = GetGenome(stack);
            return g == null ? 0 : Alleles.Cycles(g.Active(Chromosome.Lifespan));
        }

        /// <summary>A new bee stack of the given type with the given genes (and mate, for queens).</summary>
        public static ItemStack Create(IWorldAccessor world, string type, Genome genome, Genome mate = null, int quantity = 1)
        {
            Item item = world.GetItem(new AssetLocation(BeeGeneticsModSystem.ModId, "bee-" + type + "-" + genome.Species));
            if (item == null) return null;
            var stack = new ItemStack(item, quantity);
            stack.Attributes["genome"] = genome.ToTree();
            if (mate != null)
            {
                stack.Attributes["mate"] = mate.ToTree();
                stack.Attributes.SetInt("age", 0);
            }
            return stack;
        }

        /// <summary>Same bee with new genes: swaps the item code when the active species changed.</summary>
        public static ItemStack WithGenome(IWorldAccessor world, ItemStack stack, Genome genome)
        {
            if (stack?.Collectible is not ItemBee bee) return null;
            ItemStack result = Create(world, bee.BeeType, genome, GetMate(stack), stack.StackSize);
            if (result == null) return null;
            if (stack.Attributes.HasAttribute("age")) result.Attributes.SetInt("age", GetAge(stack));
            return result;
        }

        public static string AlleleName(Chromosome c, string value)
        {
            return Lang.Get(BeeGeneticsModSystem.ModId + ":" + Alleles.LangKey(c, value));
        }

        public static string ChromosomeName(Chromosome c)
        {
            return Lang.Get($"{BeeGeneticsModSystem.ModId}:chromosome-{Alleles.Key(c)}");
        }

        public override void GetHeldItemInfo(ItemSlot inSlot, StringBuilder dsc, IWorldAccessor world, bool withDebugInfo)
        {
            base.GetHeldItemInfo(inSlot, dsc, world, withDebugInfo);
            ItemStack stack = inSlot?.Itemstack;
            Genome g = GetGenome(stack);
            if (g == null) return;

            dsc.AppendLine(Lang.Get("beegenetics:info-genes"));
            foreach (Chromosome c in Alleles.All)
            {
                string active = AlleleName(c, g.Active(c));
                string line = g.IsPure(c)
                    ? Lang.Get("beegenetics:info-gene-pure", ChromosomeName(c), active)
                    : Lang.Get("beegenetics:info-gene-mixed", ChromosomeName(c), active, AlleleName(c, g.Inactive(c)));
                dsc.AppendLine(line);
            }

            BeeSpecies s = BeeSpecies.Get(g.Species);
            if (s != null)
            {
                float range = Alleles.Degrees(g.Active(Chromosome.Tolerance));
                dsc.AppendLine(Lang.Get("beegenetics:info-climate", (int)(s.PreferredTemp - range), (int)(s.PreferredTemp + range)));
            }

            if (BeeType == Queen)
            {
                Genome mate = GetMate(stack);
                if (mate != null) dsc.AppendLine(Lang.Get("beegenetics:info-mate", AlleleName(Chromosome.Species, mate.Species)));
                dsc.AppendLine(Lang.Get("beegenetics:info-age", GetAge(stack), Lifespan(stack)));
            }
        }
    }
}

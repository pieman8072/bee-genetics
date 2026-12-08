using System.Collections.Generic;
using System.Text;
using Vintagestory.API.Common;
using Vintagestory.API.Config;
using Vintagestory.API.Datastructures;

namespace BeeGenetics
{
    /// <summary>
    /// <c>genesample-blank</c> / <c>genesample-filled</c>. A filled sample holds one allele of one chromosome
    /// (attributes "chromosome" and "allele"), taken from a bee by the genetic sampler.
    /// </summary>
    public class ItemGeneSample : Item
    {
        public static bool IsBlank(ItemStack s) => s?.Collectible is ItemGeneSample g && g.Variant["state"] == "blank";
        public static bool IsFilled(ItemStack s) => s?.Collectible is ItemGeneSample g && g.Variant["state"] == "filled" && TryRead(s, out _, out _);

        public static bool TryRead(ItemStack s, out Chromosome c, out string allele)
        {
            allele = s?.Attributes.GetString("allele");
            c = Chromosome.Species;
            return s != null && Alleles.TryParseChromosome(s.Attributes.GetString("chromosome"), out c) && Alleles.IsValid(c, allele);
        }

        public static ItemStack Create(IWorldAccessor world, Chromosome c, string allele)
        {
            Item item = world.GetItem(new AssetLocation(BeeGeneticsModSystem.ModId, "genesample-filled"));
            if (item == null) return null;
            var s = new ItemStack(item);
            s.Attributes.SetString("chromosome", Alleles.Key(c));
            s.Attributes.SetString("allele", allele);
            return s;
        }

        public override string GetHeldItemName(ItemStack itemStack)
        {
            if (TryRead(itemStack, out Chromosome c, out string allele))
            {
                return Lang.Get("beegenetics:name-genesample", ItemBee.ChromosomeName(c), ItemBee.AlleleName(c, allele));
            }
            return base.GetHeldItemName(itemStack);
        }
    }

    /// <summary>
    /// <c>genetemplate</c>: a set of genes (attribute tree "genes", chromosome key → allele) built by crafting a
    /// template with filled gene samples. The imprinter writes it into a bee; the replicator grows new bees from it.
    /// </summary>
    public class ItemGeneTemplate : Item
    {
        public static bool IsTemplate(ItemStack s) => s?.Collectible is ItemGeneTemplate;

        public static Dictionary<Chromosome, string> GetGenes(ItemStack s)
        {
            var genes = new Dictionary<Chromosome, string>();
            ITreeAttribute t = s?.Attributes.GetTreeAttribute("genes");
            if (t == null) return genes;
            foreach (Chromosome c in Alleles.All)
            {
                string v = t.GetString(Alleles.Key(c));
                if (Alleles.IsValid(c, v)) genes[c] = v;
            }
            return genes;
        }

        public static void SetGenes(ItemStack s, Dictionary<Chromosome, string> genes)
        {
            var t = new TreeAttribute();
            foreach (var kv in genes) t.SetString(Alleles.Key(kv.Key), kv.Value);
            s.Attributes["genes"] = t;
        }

        /// <summary>Template + samples in the crafting grid: keep the template's genes and add (or replace) each sample's.</summary>
        public override void OnCreatedByCrafting(ItemSlot[] allInputslots, ItemSlot outputSlot, IRecipeBase byRecipe)
        {
            base.OnCreatedByCrafting(allInputslots, outputSlot, byRecipe);
            if (outputSlot?.Itemstack == null) return;
            ItemStack merged = Merge(allInputslots);
            if (merged != null) outputSlot.Itemstack.Attributes["genes"] = merged.Attributes["genes"];
        }

        /// <summary>The template the inputs make (testable without a crafting grid).</summary>
        public static ItemStack Merge(ItemSlot[] inputs)
        {
            var genes = new Dictionary<Chromosome, string>();
            ItemStack template = null;
            foreach (ItemSlot slot in inputs)
            {
                if (IsTemplate(slot?.Itemstack))
                {
                    template = slot.Itemstack;
                    foreach (var kv in GetGenes(slot.Itemstack)) genes[kv.Key] = kv.Value;
                }
            }
            foreach (ItemSlot slot in inputs)
            {
                if (ItemGeneSample.TryRead(slot?.Itemstack, out Chromosome c, out string allele) && ItemGeneSample.IsFilled(slot.Itemstack))
                {
                    genes[c] = allele;
                }
            }
            if (template == null) return null;
            var result = new ItemStack(template.Collectible);
            SetGenes(result, genes);
            return result;
        }

        public override void GetHeldItemInfo(ItemSlot inSlot, StringBuilder dsc, IWorldAccessor world, bool withDebugInfo)
        {
            base.GetHeldItemInfo(inSlot, dsc, world, withDebugInfo);
            Dictionary<Chromosome, string> genes = GetGenes(inSlot?.Itemstack);
            if (genes.Count == 0)
            {
                dsc.AppendLine(Lang.Get("beegenetics:info-template-empty"));
                return;
            }
            dsc.AppendLine(Lang.Get("beegenetics:info-genes"));
            foreach (Chromosome c in Alleles.All)
            {
                if (genes.TryGetValue(c, out string v))
                {
                    dsc.AppendLine(Lang.Get("beegenetics:info-gene-pure", ItemBee.ChromosomeName(c), ItemBee.AlleleName(c, v)));
                }
            }
            if (!genes.ContainsKey(Chromosome.Species)) dsc.AppendLine(Lang.Get("beegenetics:info-template-nospecies"));
        }
    }
}

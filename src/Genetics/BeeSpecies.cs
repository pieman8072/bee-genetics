using System;
using System.Collections.Generic;
using System.Linq;

namespace BeeGenetics
{
    /// <summary>Something a queen may produce each cycle.</summary>
    public class BeeProduct
    {
        public readonly string Code;
        public readonly float Chance;

        public BeeProduct(string code, float chance)
        {
            Code = code;
            Chance = chance;
        }
    }

    /// <summary>A bee species: its default genes, climate and products.</summary>
    public class BeeSpecies
    {
        public readonly string Code;
        public readonly bool Dominant;
        /// <summary>Temperature (°C) the species likes best.</summary>
        public readonly float PreferredTemp;
        public readonly string Speed, Lifespan, Fertility, Tolerance;
        public readonly BeeProduct[] Products;
        /// <summary>Body colour for the item textures (RGB).</summary>
        public readonly int Color;
        /// <summary>Found in wild hives and skeps (the rest only come from breeding).</summary>
        public readonly bool Wild;

        public BeeSpecies(string code, bool dominant, bool wild, float temp, string speed, string lifespan, string fertility,
            string tolerance, int color, params BeeProduct[] products)
        {
            Code = code; Dominant = dominant; Wild = wild; PreferredTemp = temp;
            Speed = speed; Lifespan = lifespan; Fertility = fertility; Tolerance = tolerance;
            Color = color; Products = products;
        }

        private const string Comb = "game:honeycomb";
        private const string Wax = "game:beeswax";
        private const string Jelly = "beegenetics:royaljelly";

        /// <summary>All species, in breeding order (wild first). Keep in step with tools/gen_assets.py.</summary>
        public static readonly BeeSpecies[] All =
        {
            new BeeSpecies("forest", true, true, 14, "slow", "short", "2", "low", 0x8a5a2b, new BeeProduct(Comb, 0.30f)),
            new BeeSpecies("meadow", true, true, 20, "slow", "normal", "2", "low", 0xd9b400, new BeeProduct(Comb, 0.30f)),
            new BeeSpecies("tundra", true, true, 0, "slowest", "normal", "2", "medium", 0xa8d0e0, new BeeProduct(Comb, 0.20f)),
            new BeeSpecies("arid", true, true, 30, "slow", "short", "3", "medium", 0xd2691e, new BeeProduct(Comb, 0.20f), new BeeProduct("game:resin", 0.10f)),
            new BeeSpecies("common", false, false, 17, "normal", "short", "2", "low", 0x9a9a7a, new BeeProduct(Comb, 0.35f)),
            new BeeSpecies("cultivated", false, false, 17, "fast", "shortest", "2", "low", 0x8fbc5a, new BeeProduct(Comb, 0.40f)),
            new BeeSpecies("noble", false, false, 18, "normal", "normal", "2", "low", 0x8a4fb0, new BeeProduct(Comb, 0.30f), new BeeProduct(Jelly, 0.10f)),
            new BeeSpecies("diligent", false, false, 18, "normal", "short", "2", "low", 0x3a9a8a, new BeeProduct(Comb, 0.30f), new BeeProduct(Wax, 0.15f)),
            new BeeSpecies("industrious", false, false, 18, "fast", "normal", "3", "low", 0xb03a2e, new BeeProduct(Comb, 0.35f), new BeeProduct(Wax, 0.30f)),
            new BeeSpecies("imperial", false, false, 18, "slow", "long", "2", "low", 0xe0b030, new BeeProduct(Comb, 0.30f), new BeeProduct(Jelly, 0.20f)),
            new BeeSpecies("temporal", false, false, 16, "slowest", "longest", "1", "none", 0x30d0c0, new BeeProduct(Comb, 0.20f), new BeeProduct("game:gear-rusty", 0.04f)),
        };

        private static readonly Dictionary<string, BeeSpecies> byCode = All.ToDictionary(s => s.Code);

        public static IEnumerable<string> Codes => All.Select(s => s.Code);

        public static BeeSpecies Get(string code)
        {
            return code != null && byCode.TryGetValue(code, out BeeSpecies s) ? s : null;
        }

        /// <summary>The wild species living in a hive at this temperature (°C).</summary>
        public static string WildSpeciesFor(float temperature, Random rnd)
        {
            if (temperature < 5) return "tundra";
            if (temperature > 26) return "arid";
            return rnd.NextDouble() < 0.5 ? "forest" : "meadow";
        }

        /// <summary>Whether a bee with this genome (plus extra °C of tolerance) works at this temperature.</summary>
        public static bool ClimateOk(Genome g, float temperature, float extraTolerance, out bool tooCold)
        {
            BeeSpecies s = Get(g.Species) ?? All[0];
            float range = Alleles.Degrees(g.Active(Chromosome.Tolerance)) + extraTolerance;
            tooCold = temperature < s.PreferredTemp;
            return Math.Abs(temperature - s.PreferredTemp) <= range;
        }
    }

    /// <summary>Two parent species that can produce a third.</summary>
    public class BeeMutation
    {
        public readonly string ParentA, ParentB, Result;
        /// <summary>Chance per offspring in an apiary (before multipliers).</summary>
        public readonly float Chance;

        public BeeMutation(string a, string b, string result, float chance)
        {
            ParentA = a; ParentB = b; Result = result; Chance = chance;
        }

        public static readonly BeeMutation[] All =
        {
            new BeeMutation("forest", "meadow", "common", 0.15f),
            new BeeMutation("forest", "tundra", "common", 0.15f),
            new BeeMutation("meadow", "arid", "common", 0.15f),
            new BeeMutation("forest", "common", "cultivated", 0.12f),
            new BeeMutation("meadow", "common", "cultivated", 0.12f),
            new BeeMutation("tundra", "common", "cultivated", 0.12f),
            new BeeMutation("arid", "common", "cultivated", 0.12f),
            new BeeMutation("common", "cultivated", "noble", 0.10f),
            new BeeMutation("common", "cultivated", "diligent", 0.10f),
            new BeeMutation("cultivated", "diligent", "industrious", 0.08f),
            new BeeMutation("noble", "industrious", "imperial", 0.06f),
            new BeeMutation("imperial", "industrious", "temporal", 0.03f),
        };

        public bool Matches(string a, string b) => (a == ParentA && b == ParentB) || (a == ParentB && b == ParentA);

        /// <summary>Every mutation these two species can give, in either order.</summary>
        public static List<BeeMutation> For(string a, string b)
        {
            return All.Where(m => m.Matches(a, b)).ToList();
        }
    }
}

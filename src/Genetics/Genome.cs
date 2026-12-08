using System;
using System.Collections.Generic;
using Vintagestory.API.Datastructures;

namespace BeeGenetics
{
    /// <summary>The five genes every bee carries, each as a pair of alleles.</summary>
    public enum Chromosome
    {
        Species = 0,
        Speed = 1,
        Lifespan = 2,
        Fertility = 3,
        Tolerance = 4
    }

    /// <summary>Allele tables for every chromosome except Species (species alleles are species codes).</summary>
    public static class Alleles
    {
        public static readonly string[] Speed = { "slowest", "slow", "normal", "fast", "fastest" };
        public static readonly float[] SpeedMul = { 0.5f, 0.75f, 1f, 1.5f, 2f };

        public static readonly string[] Lifespan = { "shortest", "short", "normal", "long", "longest" };
        public static readonly int[] LifespanCycles = { 3, 5, 8, 12, 16 };

        public static readonly string[] Fertility = { "1", "2", "3", "4" };

        public static readonly string[] Tolerance = { "none", "low", "medium", "high" };
        /// <summary>How far (in °C) from the species' preferred temperature a bee still works.</summary>
        public static readonly float[] ToleranceDegrees = { 5f, 9f, 14f, 22f };

        private static readonly HashSet<string> DominantSpeed = new HashSet<string> { "slow", "normal" };
        private static readonly HashSet<string> DominantLifespan = new HashSet<string> { "short", "normal" };
        private static readonly HashSet<string> DominantFertility = new HashSet<string> { "2" };
        private static readonly HashSet<string> DominantTolerance = new HashSet<string> { "none", "low" };

        public static readonly Chromosome[] All =
            { Chromosome.Species, Chromosome.Speed, Chromosome.Lifespan, Chromosome.Fertility, Chromosome.Tolerance };

        public static string Key(Chromosome c) => c.ToString().ToLowerInvariant();

        public static bool TryParseChromosome(string key, out Chromosome c)
        {
            foreach (Chromosome x in All)
            {
                if (Key(x) == key) { c = x; return true; }
            }
            c = Chromosome.Species;
            return false;
        }

        /// <summary>Every value an allele of this chromosome may take.</summary>
        public static IEnumerable<string> Values(Chromosome c)
        {
            switch (c)
            {
                case Chromosome.Species: return BeeSpecies.Codes;
                case Chromosome.Speed: return Speed;
                case Chromosome.Lifespan: return Lifespan;
                case Chromosome.Fertility: return Fertility;
                default: return Tolerance;
            }
        }

        public static bool IsValid(Chromosome c, string value)
        {
            if (value == null) return false;
            foreach (string v in Values(c)) if (v == value) return true;
            return false;
        }

        public static bool IsDominant(Chromosome c, string value)
        {
            switch (c)
            {
                case Chromosome.Species: return BeeSpecies.Get(value)?.Dominant ?? false;
                case Chromosome.Speed: return DominantSpeed.Contains(value);
                case Chromosome.Lifespan: return DominantLifespan.Contains(value);
                case Chromosome.Fertility: return DominantFertility.Contains(value);
                default: return DominantTolerance.Contains(value);
            }
        }

        public static float SpeedMultiplier(string value)
        {
            int i = Array.IndexOf(Speed, value);
            return i < 0 ? 1f : SpeedMul[i];
        }

        public static int Cycles(string value)
        {
            int i = Array.IndexOf(Lifespan, value);
            return i < 0 ? 8 : LifespanCycles[i];
        }

        public static int Offspring(string value)
        {
            return int.TryParse(value, out int n) ? Math.Max(1, n) : 2;
        }

        public static float Degrees(string value)
        {
            int i = Array.IndexOf(Tolerance, value);
            return i < 0 ? 9f : ToleranceDegrees[i];
        }

        /// <summary>Lang key of an allele's display name (without the mod domain).</summary>
        public static string LangKey(Chromosome c, string value)
        {
            return c == Chromosome.Species ? "species-" + value : "allele-" + Key(c) + "-" + value;
        }
    }

    /// <summary>A bee's genes: two alleles (A and B) for every chromosome.</summary>
    public class Genome
    {
        public const int Count = 5;
        public readonly string[] A = new string[Count];
        public readonly string[] B = new string[Count];

        public string Get(Chromosome c, bool second) => second ? B[(int)c] : A[(int)c];

        public void Set(Chromosome c, string a, string b)
        {
            A[(int)c] = a;
            B[(int)c] = b;
        }

        /// <summary>The allele that shows: A, unless B is dominant and A is not.</summary>
        public string Active(Chromosome c)
        {
            string a = A[(int)c], b = B[(int)c];
            if (Alleles.IsDominant(c, a) || !Alleles.IsDominant(c, b)) return a;
            return b;
        }

        public string Inactive(Chromosome c)
        {
            string a = A[(int)c], b = B[(int)c];
            return Active(c) == a ? b : a;
        }

        public string Species => Active(Chromosome.Species);

        public bool IsPure(Chromosome c) => A[(int)c] == B[(int)c];

        public bool IsValid()
        {
            foreach (Chromosome c in Alleles.All)
            {
                if (!Alleles.IsValid(c, A[(int)c]) || !Alleles.IsValid(c, B[(int)c])) return false;
            }
            return true;
        }

        public Genome Clone()
        {
            var g = new Genome();
            Array.Copy(A, g.A, Count);
            Array.Copy(B, g.B, Count);
            return g;
        }

        /// <summary>A purebred bee of the species: both alleles of every gene are the species' defaults.</summary>
        public static Genome ForSpecies(string speciesCode)
        {
            BeeSpecies s = BeeSpecies.Get(speciesCode) ?? BeeSpecies.Get("forest");
            var g = new Genome();
            g.Set(Chromosome.Species, s.Code, s.Code);
            g.Set(Chromosome.Speed, s.Speed, s.Speed);
            g.Set(Chromosome.Lifespan, s.Lifespan, s.Lifespan);
            g.Set(Chromosome.Fertility, s.Fertility, s.Fertility);
            g.Set(Chromosome.Tolerance, s.Tolerance, s.Tolerance);
            return g;
        }

        /// <summary>Writes both alleles of one chromosome (what the imprinter and the replicator do).</summary>
        public void Imprint(Chromosome c, string value)
        {
            if (!Alleles.IsValid(c, value)) return;
            Set(c, value, value);
        }

        public void ToTree(ITreeAttribute tree)
        {
            foreach (Chromosome c in Alleles.All)
            {
                tree.SetString(Alleles.Key(c) + "-a", A[(int)c]);
                tree.SetString(Alleles.Key(c) + "-b", B[(int)c]);
            }
        }

        public TreeAttribute ToTree()
        {
            var t = new TreeAttribute();
            ToTree(t);
            return t;
        }

        /// <summary>Reads a genome; missing or unknown alleles fall back to the defaults of <paramref name="fallbackSpecies"/>.</summary>
        public static Genome FromTree(ITreeAttribute tree, string fallbackSpecies)
        {
            Genome def = ForSpecies(fallbackSpecies);
            if (tree == null) return def;
            var g = new Genome();
            foreach (Chromosome c in Alleles.All)
            {
                string a = tree.GetString(Alleles.Key(c) + "-a");
                string b = tree.GetString(Alleles.Key(c) + "-b");
                if (!Alleles.IsValid(c, a)) a = def.A[(int)c];
                if (!Alleles.IsValid(c, b)) b = def.B[(int)c];
                g.Set(c, a, b);
            }
            return g;
        }

        /// <summary>
        /// One offspring of a queen (mother) and her mate (father). Each parent passes one random allele per gene.
        /// If the two species alleles passed on can mutate, the child may become the mutation's species
        /// (both species alleles), with <paramref name="mutationMultiplier"/> scaling the chance.
        /// </summary>
        public static Genome Cross(Genome mother, Genome father, Random rnd, float mutationMultiplier, out bool mutated)
        {
            var child = new Genome();
            foreach (Chromosome c in Alleles.All)
            {
                string fromMother = rnd.NextDouble() < 0.5 ? mother.A[(int)c] : mother.B[(int)c];
                string fromFather = rnd.NextDouble() < 0.5 ? father.A[(int)c] : father.B[(int)c];
                child.Set(c, fromMother, fromFather);
            }

            mutated = false;
            List<BeeMutation> options = BeeMutation.For(child.A[(int)Chromosome.Species], child.B[(int)Chromosome.Species]);
            foreach (BeeMutation m in options)
            {
                if (rnd.NextDouble() < m.Chance * mutationMultiplier)
                {
                    child.Set(Chromosome.Species, m.Result, m.Result);
                    mutated = true;
                    break;
                }
            }
            return child;
        }
    }
}

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using Vintagestory.API.Common;
using Vintagestory.API.Config;
using Vintagestory.API.Datastructures;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;
using Vintagestory.GameContent;
using Vintagestory.GameContent.Mechanics;

namespace BeeGenetics
{
    /// <summary>
    /// Checks the mod against the live game on a real server. Enabled by "SelfTestOnStart" in ModConfig/beegenetics.json
    /// (CI writes it). Writes ModData/beegenetics/selftest.txt with one PASS/FAIL/INFO line per check and a final DONE line.
    /// GUI and right-clicks need a real player, so machines are driven through the methods their ticks call, and the one
    /// right-click that is checked (the scoop on a skep) uses a stand-in player.
    /// </summary>
    public class SelfTest
    {
        private const string M = BeeGeneticsModSystem.ModId;
        private readonly ICoreServerAPI sapi;
        private readonly ILogger log;
        private readonly List<string> lines = new List<string>();
        private int passed, failed;
        private bool finished;

        public SelfTest(ICoreServerAPI sapi, ILogger log)
        {
            this.sapi = sapi;
            this.log = log;
        }

        public void Schedule()
        {
            sapi.Event.ServerRunPhase(EnumServerRunPhase.RunGame, () =>
            {
                Guard("registry checks", RunRegistryTests);
                Guard("genetics checks", RunGeneticsTests);
                Guard("item checks", RunItemTests);
                StartWorldTests();
                sapi.Event.RegisterCallback(_ =>
                {
                    if (!finished)
                    {
                        Fail("world tests", "did not finish within 120 s");
                        Finish();
                    }
                }, 120000);
            });
        }

        private IWorldAccessor World => sapi.World;
        private Item GetItem(string path) => World.GetItem(new AssetLocation(M, path));
        private Block GetBlock(string path) => World.GetBlock(new AssetLocation(M, path));

        private static readonly (string code, Type be)[] Machines =
        {
            ("industrialapiary", typeof(BlockEntityIndustrialApiary)),
            ("mutatron", typeof(BlockEntityMutatron)),
            ("sampler", typeof(BlockEntitySampler)),
            ("imprinter", typeof(BlockEntityImprinter)),
            ("replicator", typeof(BlockEntityReplicator)),
        };

        // ---------------------------------------------------------------- registries

        private void RunRegistryTests()
        {
            int bees = 0;
            foreach (BeeSpecies s in BeeSpecies.All)
            {
                foreach (string t in new[] { ItemBee.Princess, ItemBee.Drone, ItemBee.Queen })
                {
                    Item item = GetItem($"bee-{t}-{s.Code}");
                    if (item is ItemBee) bees++;
                    else Fail($"bee-{t}-{s.Code} registered as ItemBee", item?.GetType().FullName ?? "missing");
                }
                foreach (BeeProduct p in s.Products)
                {
                    Check($"{s.Code} product {p.Code} exists", World.GetItem(new AssetLocation(p.Code)) != null, "no such item");
                }
            }
            Check($"all {BeeSpecies.All.Length * 3} bee items registered", bees == BeeSpecies.All.Length * 3, $"{bees}");

            Check("blank gene sample is ItemGeneSample", GetItem("genesample-blank") is ItemGeneSample, "missing");
            Check("filled gene sample is ItemGeneSample", GetItem("genesample-filled") is ItemGeneSample, "missing");
            Check("gene template is ItemGeneTemplate", GetItem("genetemplate") is ItemGeneTemplate, "missing");
            Check("bee scoop is ItemBeeScoop", GetItem("beescoop") is ItemBeeScoop, "missing");
            Check("bee scoop wears out", (GetItem("beescoop")?.Durability ?? 0) > 0, "no durability");
            foreach (string p in new[] { "mutagen", "royaljelly", "machinecasing" })
            {
                Check($"{p} registered", GetItem(p) != null, "missing");
            }
            foreach (string k in BeeItems.UpgradeKinds)
            {
                Item up = GetItem("upgrade-" + k);
                Check($"upgrade-{k} registered and recognised", up != null && BeeItems.UpgradeKind(new ItemStack(up)) == k, up == null ? "missing" : "kind not read");
            }

            Block apiary = GetBlock("apiary");
            Check("apiary is BlockApiary", apiary is BlockApiary, apiary?.GetType().FullName ?? "missing");
            CheckEntity(apiary, typeof(BlockEntityApiary));
            foreach (var (code, be) in Machines)
            {
                Block b = GetBlock(code);
                Check($"{code} is BlockBeeMachine (mechanical power block)", b is BlockBeeMachine, b?.GetType().FullName ?? "missing");
                CheckEntity(b, be);
                bool hasMp = b?.BlockEntityBehaviors?.Any(x => x.Name == BeeGeneticsModSystem.PowerBehavior) == true
                    && World.ClassRegistry.GetBlockEntityBehaviorClass(BeeGeneticsModSystem.PowerBehavior) == typeof(BEBehaviorBeeMachine);
                Check($"{code} has the machines' power behaviour", hasMp, "missing");
                if (b is BlockBeeMachine mb)
                {
                    BlockPos origin = World.DefaultSpawnPosition.AsBlockPos;
                    Check($"{code} takes power from above and below only",
                        mb.HasMechPowerConnectorAt(World, origin, BlockFacing.UP, null)
                        && mb.HasMechPowerConnectorAt(World, origin, BlockFacing.DOWN, null)
                        && !mb.HasMechPowerConnectorAt(World, origin, BlockFacing.NORTH, null), "wrong faces");
                }
            }

            // creative tab
            int inTab = 0, ours = 0;
            foreach (CollectibleObject c in World.Blocks.Cast<CollectibleObject>().Concat(World.Items))
            {
                if (c?.Code?.Domain != M) continue;
                ours++;
                if (c.CreativeInventoryTabs != null && c.CreativeInventoryTabs.Contains(M)) inTab++;
            }
            Check("every block and item except filled samples is in the Bee Genetics tab", inTab == ours - 1, $"{inTab} of {ours}");
            CheckLang("game:tabname-" + M, "creative tab name");

            // recipes
            var outputs = new HashSet<string>();
            foreach (GridRecipe r in World.GridRecipes)
            {
                if (r?.Output?.Code?.Domain == M) outputs.Add(r.Output.Code.Path);
            }
            string[] expected = { "beescoop", "apiary", "machinecasing", "industrialapiary", "mutatron", "sampler", "imprinter",
                "replicator", "mutagen", "genesample-blank", "genetemplate" };
            foreach (string e in expected.Concat(BeeItems.UpgradeKinds.Select(k => "upgrade-" + k)))
            {
                Check($"grid recipe makes {e}", outputs.Contains(e), "no recipe loaded");
            }
            Add($"INFO {outputs.Count} distinct outputs from {World.GridRecipes.Count(r => r?.Output?.Code?.Domain == M)} grid recipes");

            // lang
            foreach (BeeSpecies s in BeeSpecies.All) CheckLang($"{M}:species-{s.Code}", "species name");
            foreach (Chromosome c in Alleles.All)
            {
                CheckLang($"{M}:chromosome-{Alleles.Key(c)}", "chromosome name");
                if (c == Chromosome.Species) continue;
                foreach (string v in Alleles.Values(c)) CheckLang($"{M}:{Alleles.LangKey(c, v)}", "allele name");
            }
            foreach (string st in MachineStatus.All) CheckLang($"{M}:{st}", "status");
            var machineInstances = new BlockEntityBeeMachine[]
            {
                new BlockEntityApiary(), new BlockEntityIndustrialApiary(), new BlockEntityMutatron(), new BlockEntitySampler(),
                new BlockEntityImprinter(), new BlockEntityReplicator()
            };
            foreach (BlockEntityBeeMachine m in machineInstances)
            {
                CheckLang($"{M}:machine-{m.MachineKey}", "machine title");
                foreach (MachineGuiSlot s in m.GuiSlots)
                {
                    if (s.LabelKey != null) CheckLang($"{M}:{s.LabelKey}", "slot label");
                    Check($"{m.MachineKey} dialog slot {s.Index} exists", s.Index < m.Inventory.Count, $"{m.Inventory.Count} slots");
                }
                Check($"{m.MachineKey} dialog shows every slot", m.GuiSlots.Length == m.Inventory.Count, $"{m.GuiSlots.Length} of {m.Inventory.Count}");
            }
            foreach (string k in new[] { "info-genes", "info-gene-pure", "info-gene-mixed", "info-climate", "info-mate", "info-age",
                "info-template-empty", "info-template-nospecies", "info-progress", "info-power", "info-notconnected", "name-genesample",
                "blockhelp-open", "handbook-guide-title", "handbook-guide-text" })
            {
                CheckLang($"{M}:{k}", "text");
            }
        }

        private void CheckEntity(Block b, Type expected)
        {
            if (b == null) return;
            Type t = b.EntityClass == null ? null : World.ClassRegistry.GetBlockEntity(b.EntityClass);
            Check($"{b.Code.Path} block entity is {expected.Name}", t == expected, t?.FullName ?? "none");
        }

        private void CheckLang(string key, string what)
        {
            string v = Lang.Get(key, "x", "y", "z");
            string bare = key.Contains(':') ? key.Substring(key.IndexOf(':') + 1) : key;
            Check($"{what} '{key}' translated", v != key && v != bare && !string.IsNullOrWhiteSpace(v), $"got '{v}'");
        }

        // ---------------------------------------------------------------- genetics (no world)

        private void RunGeneticsTests()
        {
            foreach (BeeSpecies s in BeeSpecies.All)
            {
                Genome g = Genome.ForSpecies(s.Code);
                Check($"{s.Code} default genome is valid and pure", g.IsValid() && g.Species == s.Code && Alleles.All.All(g.IsPure), "invalid");
            }
            Check("species codes are unique", BeeSpecies.Codes.Distinct().Count() == BeeSpecies.All.Length, "duplicates");
            foreach (BeeMutation m in BeeMutation.All)
            {
                Check($"mutation {m.ParentA}+{m.ParentB}->{m.Result} uses known species",
                    BeeSpecies.Get(m.ParentA) != null && BeeSpecies.Get(m.ParentB) != null && BeeSpecies.Get(m.Result) != null, "unknown species");
            }
            Check("mutations work in either order", BeeMutation.For("meadow", "forest").Any(x => x.Result == "common"), "meadow+forest gives nothing");
            Check("common + cultivated has two possible results", BeeMutation.For("cultivated", "common").Count == 2, $"{BeeMutation.For("cultivated", "common").Count}");
            Check("every non-wild species can be bred", BeeSpecies.All.Where(s => !s.Wild).All(s => BeeMutation.All.Any(m => m.Result == s.Code)), "some species unreachable");

            // dominance
            var mixed = new Genome();
            foreach (Chromosome c in Alleles.All) mixed.Set(c, Genome.ForSpecies("forest").A[(int)c], Genome.ForSpecies("forest").A[(int)c]);
            mixed.Set(Chromosome.Species, "common", "forest");
            Check("dominant species (forest) shows over recessive (common), either order", mixed.Species == "forest", mixed.Species);
            mixed.Set(Chromosome.Species, "forest", "common");
            Check("dominant species shows when it is allele A too", mixed.Species == "forest" && mixed.Inactive(Chromosome.Species) == "common", mixed.Species);
            mixed.Set(Chromosome.Species, "noble", "common");
            Check("two recessive species: allele A shows", mixed.Species == "noble", mixed.Species);
            mixed.Set(Chromosome.Speed, "fastest", "slow");
            Check("dominant speed allele (slow) shows over fastest", mixed.Active(Chromosome.Speed) == "slow", mixed.Active(Chromosome.Speed));

            // save/load
            Genome round = Genome.FromTree(mixed.ToTree(), "forest");
            Check("genome survives saving", Alleles.All.All(c => round.A[(int)c] == mixed.A[(int)c] && round.B[(int)c] == mixed.B[(int)c]), "differs");
            var broken = new TreeAttribute();
            broken.SetString("species-a", "dragon");
            Genome repaired = Genome.FromTree(broken, "meadow");
            Check("unknown alleles fall back to the species defaults", repaired.IsValid() && repaired.A[0] == "meadow", repaired.A[0]);

            // crossing
            var rnd = new Random(1234);
            Genome forest = Genome.ForSpecies("forest"), meadow = Genome.ForSpecies("meadow");
            bool allFromParents = true, anyMutated = false;
            for (int i = 0; i < 200; i++)
            {
                Genome child = Genome.Cross(forest, meadow, rnd, 0f, out bool mutated);
                anyMutated |= mutated;
                foreach (Chromosome c in Alleles.All)
                {
                    allFromParents &= child.A[(int)c] == forest.A[(int)c] && child.B[(int)c] == meadow.A[(int)c];
                }
            }
            Check("offspring take one allele from each parent (mutation off)", allFromParents && !anyMutated, $"mutated {anyMutated}");
            int common = 0;
            for (int i = 0; i < 50; i++)
            {
                Genome child = Genome.Cross(forest, meadow, rnd, 100f, out bool mutated);
                if (mutated && child.Species == "common" && child.IsPure(Chromosome.Species)) common++;
            }
            Check("forest x meadow mutates into common (forced chance)", common == 50, $"{common}/50");
            int natural = 0;
            for (int i = 0; i < 2000; i++)
            {
                Genome.Cross(forest, meadow, rnd, 1f, out bool mutated);
                if (mutated) natural++;
            }
            Check("natural forest x meadow mutation rate is near 15%", natural > 200 && natural < 400, $"{natural}/2000");

            // climate and wild bees
            Check("cold hive gives tundra bees", BeeSpecies.WildSpeciesFor(-5, rnd) == "tundra", "");
            Check("hot hive gives arid bees", BeeSpecies.WildSpeciesFor(32, rnd) == "arid", "");
            string mild = BeeSpecies.WildSpeciesFor(15, rnd);
            Check("mild hive gives forest or meadow bees", mild == "forest" || mild == "meadow", mild);
            Check("forest bee works at 14 °C", BeeSpecies.ClimateOk(forest, 14, 0, out _), "");
            Check("forest bee stops at 40 °C (too hot)", !BeeSpecies.ClimateOk(forest, 40, 0, out bool cold) && !cold, "");
            Check("forest bee stops at -20 °C (too cold)", !BeeSpecies.ClimateOk(forest, -20, 0, out cold) && cold, "");
            Check("extra tolerance (climate upgrades) widens the range", BeeSpecies.ClimateOk(forest, 40, 30, out _), "");
        }

        // ---------------------------------------------------------------- items (no world)

        private void RunItemTests()
        {
            Genome forest = Genome.ForSpecies("forest");
            ItemStack princess = ItemBee.Create(World, ItemBee.Princess, forest);
            Check("ItemBee.Create makes a forest princess", princess?.Collectible.Code.Path == "bee-princess-forest", princess?.Collectible.Code.ToString() ?? "null");
            Check("bee genome reads back", ItemBee.GetGenome(princess)?.Species == "forest", "");
            var bare = new ItemStack(GetItem("bee-drone-noble"));
            Check("a bee without genes (creative) reads as its species' defaults", ItemBee.GetGenome(bare)?.Species == "noble" && ItemBee.GetGenome(bare).IsValid(), "");

            Genome changed = forest.Clone();
            changed.Imprint(Chromosome.Species, "meadow");
            ItemStack swapped = ItemBee.WithGenome(World, princess, changed);
            Check("changing the species changes the item", swapped?.Collectible.Code.Path == "bee-princess-meadow", swapped?.Collectible.Code.ToString() ?? "null");

            ItemStack queen = ItemBee.Create(World, ItemBee.Queen, forest, Genome.ForSpecies("meadow"));
            Check("queen remembers her mate", ItemBee.GetMate(queen)?.Species == "meadow" && ItemBee.GetAge(queen) == 0, "");
            Check("queen lifespan comes from her lifespan gene (short = 5)", ItemBee.Lifespan(queen) == 5, $"{ItemBee.Lifespan(queen)}");
            Check("drones stack, princesses don't", GetItem("bee-drone-forest").MaxStackSize > 1 && GetItem("bee-princess-forest").MaxStackSize == 1, "");

            ItemStack sample = ItemGeneSample.Create(World, Chromosome.Speed, "fastest");
            Check("gene sample stores its gene", ItemGeneSample.IsFilled(sample) && ItemGeneSample.TryRead(sample, out Chromosome c, out string a) && c == Chromosome.Speed && a == "fastest", "");
            Check("blank sample is blank", ItemGeneSample.IsBlank(new ItemStack(GetItem("genesample-blank"))), "");
            Check("a filled sample without genes is not usable", !ItemGeneSample.IsFilled(new ItemStack(GetItem("genesample-filled"))), "");

            var template = new ItemStack(GetItem("genetemplate"));
            ItemGeneTemplate.SetGenes(template, new Dictionary<Chromosome, string> { { Chromosome.Species, "noble" } });
            ItemStack merged = ItemGeneTemplate.Merge(new ItemSlot[] { new DummySlot(template), new DummySlot(sample) });
            Dictionary<Chromosome, string> genes = ItemGeneTemplate.GetGenes(merged);
            Check("crafting a template with a sample adds the gene and keeps the old ones",
                genes.Count == 2 && genes[Chromosome.Species] == "noble" && genes[Chromosome.Speed] == "fastest", string.Join(",", genes.Select(kv => kv.Key + "=" + kv.Value)));

            // scoop
            Block skep = World.Blocks.FirstOrDefault(b => b is BlockSkep && b.Variant["type"] == "populated");
            Block hive = World.Blocks.FirstOrDefault(b => b is BlockBeehive);
            Check("vanilla populated skep found", skep != null, "no BlockSkep with type populated");
            Check("vanilla wild beehive found", hive != null, "no BlockBeehive");
            if (skep != null)
            {
                Check("scoop catches from a populated skep", ItemBeeScoop.IsCatchable(skep), skep.Code.ToString());
                Block empty = ItemBeeScoop.EmptiedBlock(World, skep);
                Check("emptied skep becomes an empty skep", empty is BlockSkep && empty.Variant["type"] == "empty", empty?.Code?.ToString() ?? "null");
                Block emptySkep = World.Blocks.FirstOrDefault(b => b is BlockSkep && b.Variant["type"] == "empty");
                Check("scoop ignores empty skeps", emptySkep == null || !ItemBeeScoop.IsCatchable(emptySkep), "");
            }
            if (hive != null)
            {
                Check("scoop catches from a wild beehive", ItemBeeScoop.IsCatchable(hive), hive.Code.ToString());
                Check("wild hive is used up", ItemBeeScoop.EmptiedBlock(World, hive)?.BlockId == 0, "");
            }
            if (skep != null) TestScoopClick(skep);
            ItemStack[] caught = ItemBeeScoop.Catch(World, 15, new Random(5));
            Check("a catch is a princess and two drones of the same wild species",
                caught.Length == 2 && ItemBee.IsBee(caught[0], ItemBee.Princess) && ItemBee.IsBee(caught[1], ItemBee.Drone) && caught[1].StackSize == 2
                && ItemBee.GetGenome(caught[0]).Species == ItemBee.GetGenome(caught[1]).Species, "");
        }

        /// <summary>The block gets a right-click before the item does, so the skep has to pass it on to the scoop.</summary>
        private void TestScoopClick(Block skep)
        {
            MethodInfo target = typeof(BlockSkep).GetMethod(nameof(BlockSkep.OnBlockInteractStart));
            Patches info = target == null ? null : Harmony.GetPatchInfo(target);
            bool patched = info != null && info.Prefixes.Any(p => p.owner == M);
            Check("skeps pass a right-click on to the bee scoop", patched, target == null ? "method not found" : "no prefix from " + M);
            if (!patched) return; // unpatched, the next line would really pick a skep up
            var sel = new BlockSelection { Position = World.DefaultSpawnPosition.AsBlockPos };
            Check("a skep isn't picked up with the bee scoop in hand", !skep.OnBlockInteractStart(World, PlayerHolding(GetItem("beescoop")), sel), "the skep took the click");
            bool result = true;
            Check("a skep is still picked up with an empty hand or another item",
                PatchSkepInteract.Prefix(PlayerHolding(null), ref result) && PatchSkepInteract.Prefix(PlayerHolding(GetItem("mutagen")), ref result) && result, "blocked");
        }

        private static IPlayer PlayerHolding(Item item)
        {
            var slot = new DummySlot(item == null ? null : new ItemStack(item));
            return StandIn.For<IPlayer>("get_InventoryManager", StandIn.For<IPlayerInventoryManager>("get_ActiveHotbarSlot", slot));
        }

        /// <summary>An object that only knows the answer to one call; every other call gives nothing.</summary>
        public class StandIn : DispatchProxy
        {
            private string call;
            private object answer;

            public static T For<T>(string call, object answer) where T : class
            {
                T t = Create<T, StandIn>();
                var s = (StandIn)(object)t;
                s.call = call;
                s.answer = answer;
                return t;
            }

            protected override object Invoke(MethodInfo m, object[] args)
            {
                if (m.Name == call) return answer;
                return m.ReturnType.IsValueType && m.ReturnType != typeof(void) ? Activator.CreateInstance(m.ReturnType) : null;
            }
        }

        // ---------------------------------------------------------------- world

        private void StartWorldTests()
        {
            BlockPos spawn = sapi.World.DefaultSpawnPosition.AsBlockPos;
            int cs = GlobalConstants.ChunkSize;
            sapi.WorldManager.LoadChunkColumnPriority(spawn.X / cs, spawn.Z / cs, new ChunkLoadOptions
            {
                OnLoaded = () => sapi.Event.EnqueueMainThreadTask(() =>
                {
                    if (!finished) Guard("world tests", RunWorldTests, true);
                    Finish();
                }, "beegenetics-selftest")
            });
        }

        private BlockPos floor;
        private BlockPos At(int dx, int dy, int dz) => floor.AddCopy(dx, dy, dz);

        private T Place<T>(string code, int dx) where T : BlockEntity
        {
            Block b = GetBlock(code);
            BlockPos p = At(dx, 1, 0);
            World.BlockAccessor.SetBlock(b.Id, p);
            var be = World.BlockAccessor.GetBlockEntity(p) as T;
            Check($"placed {code} has its block entity", be != null, World.BlockAccessor.GetBlockEntity(p)?.GetType().FullName ?? "none");
            return be;
        }

        private ItemStack Bee(string type, string species, int qty = 1) => ItemBee.Create(World, type, Genome.ForSpecies(species), null, qty);

        private List<ItemStack> Outputs(BlockEntityBeeMachine be) =>
            be.Inventory.Where(s => s is ItemSlotOutput && !s.Empty).Select(s => s.Itemstack).ToList();

        private void RunWorldTests()
        {
            IBlockAccessor ba = World.BlockAccessor;
            floor = World.DefaultSpawnPosition.AsBlockPos;
            floor.Y = Math.Min(ba.MapSizeY - 20, World.SeaLevel + 60);
            Block granite = World.GetBlock(new AssetLocation("game:rock-granite"));
            for (int dx = -2; dx <= 14; dx++)
                for (int dz = -2; dz <= 2; dz++)
                {
                    ba.SetBlock(granite.Id, At(dx, 0, dz));
                    for (int dy = 1; dy <= 5; dy++) ba.SetBlock(0, At(dx, dy, dz));
                }
            var cfg = BeeGeneticsModSystem.Config;

            // ---- apiary
            var apiary = Place<BlockEntityApiary>("apiary", 0);
            if (apiary != null)
            {
                Check("apiary needs no power", !apiary.NeedsPower && apiary.HasPower, "");
                apiary.Step(0, 14);
                Check("empty apiary asks for bees", apiary.Status == "status-noqueen", apiary.Status);
                Check("apiary queen slot refuses drones",
                    !apiary.Inventory[BlockEntityApiary.QueenSlot].CanHold(new DummySlot(Bee(ItemBee.Drone, "forest"))), "accepted");
                apiary.Inventory[BlockEntityApiary.QueenSlot].Itemstack = Bee(ItemBee.Princess, "forest");
                apiary.Step(0, 14);
                Check("princess without drone waits for a drone", apiary.Status == "status-nodrone", apiary.Status);
                apiary.Inventory[BlockEntityApiary.DroneSlot].Itemstack = Bee(ItemBee.Drone, "meadow", 3);
                apiary.Step(0, 14);
                ItemStack q = apiary.Inventory[BlockEntityApiary.QueenSlot].Itemstack;
                Check("princess and drone mate into a queen", ItemBee.IsBee(q, ItemBee.Queen) && ItemBee.GetMate(q)?.Species == "meadow", q?.Collectible.Code.ToString() ?? "empty");
                Check("mating uses one drone", apiary.Inventory[BlockEntityApiary.DroneSlot].StackSize == 2, $"{apiary.Inventory[BlockEntityApiary.DroneSlot].StackSize}");
                apiary.Step(cfg.ApiaryCycleHours * 0.5, 50);
                Check("queen stops when it is too hot", apiary.Status == "status-toohot", apiary.Status);
                apiary.Step(cfg.ApiaryCycleHours * 0.5, -30);
                Check("queen stops when it is too cold", apiary.Status == "status-toocold", apiary.Status);
                Check("no cycles pass while the climate is wrong", ItemBee.GetAge(apiary.Inventory[0].Itemstack) == 0, $"age {ItemBee.GetAge(apiary.Inventory[0].Itemstack)}");
                apiary.Step(cfg.ApiaryCycleHours * 2.2, 14);
                Check("two cycles age the queen by two", ItemBee.GetAge(apiary.Inventory[0].Itemstack) == 2 && apiary.Status == "status-working",
                    $"age {ItemBee.GetAge(apiary.Inventory[0].Itemstack)}, {apiary.Status}");
                apiary.Step(cfg.ApiaryCycleHours * 10, 14);
                List<ItemStack> outs = Outputs(apiary);
                int princesses = outs.Where(s => ItemBee.IsBee(s, ItemBee.Princess)).Sum(s => s.StackSize);
                int drones = outs.Where(s => ItemBee.IsBee(s, ItemBee.Drone)).Sum(s => s.StackSize);
                Check("old queen dies and leaves one princess and her fertility's drones (2)", princesses == 1 && drones == 2,
                    $"{princesses} princesses, {drones} drones: {string.Join(", ", outs.Select(s => s.StackSize + "x" + s.Collectible.Code.Path))}");
                Check("the young carry forest and meadow genes", outs.Where(s => ItemBee.IsBee(s)).All(s =>
                {
                    Genome g = ItemBee.GetGenome(s);
                    return g.IsValid() && new[] { "forest", "meadow", "common" }.Contains(g.A[0]) && new[] { "forest", "meadow", "common" }.Contains(g.B[0]);
                }), "foreign genes");
                Add("INFO apiary products after one queen: " + string.Join(", ", outs.Where(s => !ItemBee.IsBee(s)).Select(s => s.StackSize + "x" + s.Collectible.Code.Path)));
                Check("the dead queen's slot is free", apiary.Inventory[0].Empty || ItemBee.IsBee(apiary.Inventory[0].Itemstack, ItemBee.Queen), "");

                // one free slot left when the queen dies: the princess gets it, whatever the queen makes that cycle
                Item filler = GetItem("royaljelly");
                bool princessKept = true;
                float normalYield = cfg.ProductionMultiplier;
                cfg.ProductionMultiplier = 20f; // products every cycle
                for (int round = 0; round < 10; round++)
                {
                    for (int i = 0; i < BlockEntityApiary.OutputCount; i++)
                    {
                        apiary.Inventory[BlockEntityApiary.FirstOutput + i].Itemstack = i == 0 ? null : new ItemStack(filler, filler.MaxStackSize);
                    }
                    Genome old = Genome.ForSpecies("forest");
                    ItemStack last = ItemBee.Create(World, ItemBee.Queen, old, old);
                    ItemBee.SetAge(last, ItemBee.Lifespan(last) - 1);
                    apiary.Inventory[BlockEntityApiary.QueenSlot].Itemstack = last;
                    apiary.Inventory[BlockEntityApiary.DroneSlot].Itemstack = null;
                    apiary.DoCycle();
                    princessKept &= Outputs(apiary).Any(s => ItemBee.IsBee(s, ItemBee.Princess));
                }
                Check("with one free slot the new princess stays in the apiary", princessKept, "dropped on the ground");
                for (int i = 0; i < BlockEntityApiary.OutputCount; i++)
                {
                    apiary.Inventory[BlockEntityApiary.FirstOutput + i].Itemstack = i == 0 ? null : new ItemStack(filler, filler.MaxStackSize);
                }
                Genome young = Genome.ForSpecies("forest");
                apiary.Inventory[BlockEntityApiary.QueenSlot].Itemstack = ItemBee.Create(World, ItemBee.Queen, young, young);
                apiary.Step(cfg.ApiaryCycleHours * 4, 14);
                ItemStack waiting = apiary.Inventory[BlockEntityApiary.QueenSlot].Itemstack;
                Check("an apiary that fills up while catching up waits", apiary.Status == "status-full" && ItemBee.GetAge(waiting) == 1, $"{apiary.Status}, age {ItemBee.GetAge(waiting)}");
                cfg.ProductionMultiplier = normalYield;

                TestFullApiary(apiary, filler);

                var tree = new TreeAttribute();
                apiary.ToTreeAttributes(tree);
                Check("apiary saves its inventory", tree.HasAttribute("inventory"), "no inventory attribute");
            }

            // ---- industrial apiary
            var ind = Place<BlockEntityIndustrialApiary>("industrialapiary", 2);
            if (ind != null)
            {
                Check("industrial apiary has a power consumer", ind.PowerConsumer != null, "no BEBehaviorMPConsumer");
                Check("industrial apiary without an axle has no power", !ind.HasPower && ind.PowerSpeed == 0, $"{ind.PowerSpeed}");
                ind.Inventory[BlockEntityApiary.QueenSlot].Itemstack = Bee(ItemBee.Princess, "forest");
                ind.Inventory[BlockEntityApiary.DroneSlot].Itemstack = Bee(ItemBee.Drone, "forest", 2);
                ind.TickForTest(0.5f);
                Check("industrial apiary without power waits", ind.Status == "status-nopower" || ind.Status == "status-toocold" || ind.Status == "status-toohot", ind.Status);
                Item prod = GetItem("upgrade-production"), auto = GetItem("upgrade-automation"), life = GetItem("upgrade-lifespan");
                ind.Inventory[ind.FirstUpgrade].Itemstack = new ItemStack(prod, 3);
                ind.Inventory[ind.FirstUpgrade + 1].Itemstack = new ItemStack(auto, 2);
                ind.Inventory[ind.FirstUpgrade + 2].Itemstack = new ItemStack(life, 2);
                Check("upgrades are counted and capped", ind.Upgrades("production") == 3 && ind.Upgrades("automation") == 1 && ind.Upgrades("lifespan") == 2,
                    $"{ind.Upgrades("production")}/{ind.Upgrades("automation")}/{ind.Upgrades("lifespan")}");
                Check("upgrade slots refuse bees", !ind.Inventory[ind.FirstUpgrade + 3].CanHold(new DummySlot(Bee(ItemBee.Drone, "forest"))), "accepted");
                ind.Step(0, 14);
                ItemStack q = ind.Inventory[0].Itemstack;
                Check("two lifespan upgrades: short (5) becomes 3 cycles", ind.EffectiveLifespan(q) == 3, $"{ind.EffectiveLifespan(q)}");
                ind.Step(cfg.ApiaryCycleHours * 3.5, 14);
                ItemStack next = ind.Inventory[0].Itemstack;
                Check("automation puts the new princess back and mates her again", ItemBee.IsBee(next, ItemBee.Queen) || ItemBee.IsBee(next, ItemBee.Princess),
                    next?.Collectible.Code.ToString() ?? "empty");
            }

            // ---- mutatron
            var mut = Place<BlockEntityMutatron>("mutatron", 4);
            if (mut != null)
            {
                Check("mutatron has a power consumer", mut.PowerConsumer != null, "");
                Check("empty mutatron asks for a princess", mut.Blocked() == "status-needprincess", mut.Blocked() ?? "null");
                mut.Inventory[BlockEntityMutatron.PrincessSlot].Itemstack = Bee(ItemBee.Princess, "forest");
                mut.Inventory[BlockEntityMutatron.DroneSlot].Itemstack = Bee(ItemBee.Drone, "forest");
                mut.Inventory[BlockEntityMutatron.MutagenSlot].Itemstack = new ItemStack(GetItem("mutagen"), 2);
                Check("forest + forest can't mutate", mut.Blocked() == "status-nomutation", mut.Blocked() ?? "null");
                mut.Inventory[BlockEntityMutatron.DroneSlot].Itemstack = Bee(ItemBee.Drone, "meadow");
                Check("forest + meadow + mutagen is ready", mut.Blocked() == null, mut.Blocked() ?? "null");
                mut.TickForTest(0.5f);
                Check("mutatron without power says so", mut.Status == "status-nopower" && mut.Progress == 0, $"{mut.Status} {mut.Progress}");
                Check("mutatron runs the job", mut.ProcessNow(), "");
                ItemStack q = mut.Inventory[BlockEntityMutatron.OutputSlot].Itemstack;
                Check("mutatron makes a common queen mated with a common drone",
                    ItemBee.IsBee(q, ItemBee.Queen) && ItemBee.GetGenome(q).Species == "common" && ItemBee.GetMate(q)?.Species == "common",
                    q?.Collectible.Code.ToString() ?? "empty");
                Check("mutatron used the princess, the drone and one mutagen",
                    mut.Inventory[0].Empty && mut.Inventory[1].Empty && mut.Inventory[2].StackSize == 1, "");
                mut.Inventory[BlockEntityMutatron.PrincessSlot].Itemstack = Bee(ItemBee.Princess, "forest");
                mut.Inventory[BlockEntityMutatron.DroneSlot].Itemstack = Bee(ItemBee.Drone, "meadow");
                Check("mutatron waits while its output is full", mut.Blocked() == "status-full", mut.Blocked() ?? "null");
            }

            // ---- sampler
            var smp = Place<BlockEntitySampler>("sampler", 6);
            if (smp != null)
            {
                ItemStack drone = Bee(ItemBee.Drone, "industrious");
                Genome dg = ItemBee.GetGenome(drone);
                smp.Inventory[BlockEntitySampler.BeeSlot].Itemstack = drone;
                smp.Inventory[BlockEntitySampler.BlankSlot].Itemstack = new ItemStack(GetItem("genesample-blank"), 3);
                Check("sampler runs the job", smp.ProcessNow(), smp.Blocked() ?? "");
                ItemStack s = smp.Inventory[BlockEntitySampler.OutputSlot].Itemstack;
                Check("sampler makes a sample of one of the bee's genes",
                    ItemGeneSample.TryRead(s, out Chromosome c, out string allele) && (dg.A[(int)c] == allele || dg.B[(int)c] == allele),
                    s?.Collectible.Code.ToString() ?? "empty");
                Check("sampler used the bee and one blank", smp.Inventory[0].Empty && smp.Inventory[1].StackSize == 2, "");
            }

            // ---- imprinter
            var imp = Place<BlockEntityImprinter>("imprinter", 8);
            if (imp != null)
            {
                imp.Inventory[BlockEntityImprinter.BeeSlot].Itemstack = Bee(ItemBee.Drone, "forest", 2);
                imp.Inventory[BlockEntityImprinter.TemplateSlot].Itemstack = ItemGeneSample.Create(World, Chromosome.Speed, "fastest");
                Check("imprinter runs with a sample", imp.ProcessNow(), imp.Blocked() ?? "");
                ItemStack o = imp.Inventory[BlockEntityImprinter.OutputSlot].Itemstack;
                Genome og = ItemBee.GetGenome(o);
                Check("imprinted drone has pure fastest speed", og != null && og.IsPure(Chromosome.Speed) && og.Active(Chromosome.Speed) == "fastest" && og.Species == "forest", "");
                Check("imprinter keeps the sample and does one bee at a time",
                    ItemGeneSample.IsFilled(imp.Inventory[1].Itemstack) && imp.Inventory[0].StackSize == 1, "");
                imp.Inventory[BlockEntityImprinter.OutputSlot].Itemstack = null;
                var t = new ItemStack(GetItem("genetemplate"));
                ItemGeneTemplate.SetGenes(t, new Dictionary<Chromosome, string> { { Chromosome.Species, "imperial" }, { Chromosome.Fertility, "4" } });
                imp.Inventory[BlockEntityImprinter.TemplateSlot].Itemstack = t;
                Check("imprinter runs with a template", imp.ProcessNow(), imp.Blocked() ?? "");
                o = imp.Inventory[BlockEntityImprinter.OutputSlot].Itemstack;
                Check("imprinting a species gene turns the drone into that species", o?.Collectible.Code.Path == "bee-drone-imperial"
                    && ItemBee.GetGenome(o).Active(Chromosome.Fertility) == "4", o?.Collectible.Code.ToString() ?? "empty");
            }

            // ---- replicator
            var rep = Place<BlockEntityReplicator>("replicator", 10);
            if (rep != null)
            {
                var t = new ItemStack(GetItem("genetemplate"));
                ItemGeneTemplate.SetGenes(t, new Dictionary<Chromosome, string> { { Chromosome.Speed, "fast" } });
                rep.Inventory[BlockEntityReplicator.TemplateSlot].Itemstack = t;
                rep.Inventory[BlockEntityReplicator.MutagenSlot].Itemstack = new ItemStack(GetItem("mutagen"), 3);
                Check("replicator refuses a template without a species", rep.Blocked() == "status-nospecies", rep.Blocked() ?? "null");
                ItemGeneTemplate.SetGenes(t, new Dictionary<Chromosome, string> { { Chromosome.Species, "noble" }, { Chromosome.Speed, "fastest" } });
                Check("replicator runs (drone)", rep.ProcessNow(), rep.Blocked() ?? "");
                ItemStack o = rep.Inventory[BlockEntityReplicator.OutputSlot].Itemstack;
                Check("replicator grows a noble drone with the template's speed",
                    o?.Collectible.Code.Path == "bee-drone-noble" && ItemBee.GetGenome(o).Active(Chromosome.Speed) == "fastest", o?.Collectible.Code.ToString() ?? "empty");
                rep.Inventory[BlockEntityReplicator.OutputSlot].Itemstack = null;
                rep.Inventory[BlockEntityReplicator.JellySlot].Itemstack = new ItemStack(GetItem("royaljelly"), 1);
                Check("replicator runs (princess)", rep.ProcessNow(), rep.Blocked() ?? "");
                o = rep.Inventory[BlockEntityReplicator.OutputSlot].Itemstack;
                Check("with royal jelly it grows a princess", o?.Collectible.Code.Path == "bee-princess-noble", o?.Collectible.Code.ToString() ?? "empty");
                Check("replicator used mutagen and jelly, kept the template",
                    rep.Inventory[1].StackSize == 1 && rep.Inventory[2].Empty && ItemGeneTemplate.IsTemplate(rep.Inventory[0].Itemstack), "");
            }

            TestPower();

            float temp = ba.GetClimateAt(At(0, 1, 0), EnumGetClimateMode.NowValues)?.Temperature ?? float.NaN;
            Add($"INFO temperature at the test site: {temp:0.#} °C");
        }

        /// <summary>A queen on her last cycle waits until there is room for a princess, two drones and her product.</summary>
        private void TestFullApiary(BlockEntityApiary apiary, Item filler)
        {
            var cfg = BeeGeneticsModSystem.Config;
            void Fill(int freeSlots)
            {
                for (int i = 0; i < BlockEntityApiary.OutputCount; i++)
                {
                    apiary.Inventory[BlockEntityApiary.FirstOutput + i].Itemstack = i < freeSlots ? null : new ItemStack(filler, filler.MaxStackSize);
                }
            }
            Genome g = Genome.ForSpecies("forest");
            ItemStack last = ItemBee.Create(World, ItemBee.Queen, g, g);
            ItemBee.SetAge(last, ItemBee.Lifespan(last) - 1);
            apiary.Inventory[BlockEntityApiary.QueenSlot].Itemstack = last;
            apiary.Inventory[BlockEntityApiary.DroneSlot].Itemstack = null;
            Fill(3);
            apiary.Step(cfg.ApiaryCycleHours * 2, 14);
            Check("a dying queen waits when her young and products don't all fit", ItemBee.IsBee(apiary.Inventory[0].Itemstack, ItemBee.Queen)
                && apiary.Status == "status-full" && apiary.FreeOutputSlots() == 3, $"{apiary.Status}, {apiary.FreeOutputSlots()} free");
            Fill(4);
            apiary.Step(0, 14);
            List<ItemStack> outs = Outputs(apiary);
            Check("with room for all of it she leaves a princess and two drones in the apiary", apiary.Inventory[0].Empty
                && outs.Count(s => ItemBee.IsBee(s, ItemBee.Princess)) == 1 && outs.Where(s => ItemBee.IsBee(s, ItemBee.Drone)).Sum(s => s.StackSize) == 2,
                string.Join(", ", outs.Select(s => s.StackSize + "x" + s.Collectible.Code.Path)));
        }

        // ---- mechanical power: three machines on top of each other, turned from above through a gear

        private BEBehaviorMPBase Mech(BlockPos pos) => World.BlockAccessor.GetBlockEntity(pos)?.GetBehavior<BEBehaviorMPBase>();

        private void PlaceLikeAPlayer(string code, BlockPos pos)
        {
            Block b = GetBlock(code);
            string failure = "";
            bool ok = b.TryPlaceBlock(World, null, new ItemStack(b), new BlockSelection { Position = pos, Face = BlockFacing.UP }, ref failure);
            if (!ok) Fail("placing " + code, failure);
        }

        private void TestPower()
        {
            IBlockAccessor ba = World.BlockAccessor;
            var cfg = BeeGeneticsModSystem.Config;
            Block Gear(char a, char b) => World.Blocks.FirstOrDefault(x => x is BlockAngledGears && x.Variant["orientation"] is string o && o.Length == 2 && o.Contains(a) && o.Contains(b));
            Block gear = Gear('e', 'd'), gearUp = Gear('e', 'u');
            Block rotor = World.Blocks.FirstOrDefault(b => b is BlockCreativeRotor && b.Variant["side"] == "east");
            if (gear == null || gearUp == null || rotor == null) { Fail("mechanical power", "no vanilla angled gear or creative rotor"); return; }

            // in the air between the machines above, so it stays in the chunk that is loaded for sure
            BlockPos bottom = At(5, 2, 0), middle = At(5, 3, 0), top = At(5, 4, 0), rotorPos = At(6, 5, 0);
            PlaceLikeAPlayer("sampler", bottom);
            PlaceLikeAPlayer("mutatron", middle);
            PlaceLikeAPlayer("industrialapiary", top);
            ba.SetBlock(gear.Id, At(5, 5, 0));
            ba.SetBlock(rotor.Id, rotorPos);
            MechanicalNetwork net = Mech(rotorPos)?.Network;
            Check("power goes through a stack of three machines", net != null && new[] { top, middle, bottom }.All(p => Mech(p)?.Network == net),
                $"rotor {net?.networkId}, top {Mech(top)?.NetworkId}, middle {Mech(middle)?.NetworkId}, bottom {Mech(bottom)?.NetworkId}");

            foreach (BlockPos p in new[] { top, middle, bottom })
            {
                // the machine must be drawn as a normal block, from a shape the game can still find
                Block b = ba.GetBlock(p);
                Check($"{b.Code.Path} stands still while powered", Mech(p)?.Shape == null && !ba.GetBlockEntity(p).OnTesselation(null, null), "drawn as a turning part");
                Check($"{b.Code.Path} keeps the path of its shape", b.Shape.Base.Path == "block/machine", b.Shape.Base.ToString());
            }

            if (net != null && ba.GetBlockEntity(top) is BlockEntityIndustrialApiary ind)
            {
                net.Speed = cfg.MinPowerSpeed * 1.01f;
                Check("a barely turning industrial apiary is no slower than a wooden one", ind.CycleRate >= 1f, $"{ind.CycleRate}");
                net.Speed = 0.43f; // what one windmill with five sails reaches in a good wind with one machine on it
                Check("on one good windmill the industrial apiary is about twice as fast as a wooden one", ind.CycleRate > 1.7f && ind.CycleRate < 2.3f, $"{ind.CycleRate}");
                TestCatchUp(ind);
            }

            ba.SetBlock(0, middle);
            net = Mech(rotorPos)?.Network;
            Check("without the middle machine the one above it still has power", net != null && Mech(top)?.Network == net, "no network");
            Check("without the middle machine the one below it is cut off", net != null && Mech(bottom) != null && Mech(bottom).Network != net, "still turned by the rotor");
            PlaceLikeAPlayer("mutatron", middle);
            Check("putting the middle machine back brings the power back", Mech(bottom)?.Network != null && Mech(bottom).Network == Mech(top)?.Network, "no network");

            // turned from below: a machine that closes the gap between one with power and one without
            ba.SetBlock(0, rotorPos);
            for (int y = 5; y >= 2; y--) ba.SetBlock(0, At(5, y, 0));
            rotorPos = At(6, 2, 0);
            PlaceLikeAPlayer("sampler", At(5, 3, 0));
            PlaceLikeAPlayer("mutatron", At(5, 5, 0));
            ba.SetBlock(gearUp.Id, At(5, 2, 0)); // after the machine: a gear drops a side that leads nowhere
            ba.SetBlock(rotor.Id, rotorPos);
            PlaceLikeAPlayer("imprinter", At(5, 4, 0));
            net = Mech(rotorPos)?.Network;
            Check("a machine placed between one with power and one without connects both", net != null && new[] { 3, 4, 5 }.All(y => Mech(At(5, y, 0))?.Network == net),
                $"rotor {net?.networkId}, bottom to top {Mech(At(5, 3, 0))?.NetworkId}, {Mech(At(5, 4, 0))?.NetworkId}, {Mech(At(5, 5, 0))?.NetworkId}");
        }

        /// <summary>Loads a saved industrial apiary without its power, 24 game hours later, as after coming back to it.</summary>
        private void TestCatchUp(BlockEntityIndustrialApiary ind)
        {
            var cfg = BeeGeneticsModSystem.Config;
            float normalDegrees = cfg.ClimateUpgradeDegrees;
            cfg.ClimateUpgradeDegrees = 500; // whatever the weather is here
            Genome g = Genome.ForSpecies("temporal"); // lives 16 cycles
            ind.Inventory[BlockEntityApiary.QueenSlot].Itemstack = ItemBee.Create(World, ItemBee.Queen, g, g);
            ind.Inventory[ind.FirstUpgrade].Itemstack = new ItemStack(GetItem("upgrade-climate"));
            ind.TickForTest(0.5f);
            float rate = ind.CycleRate;
            var saved = new TreeAttribute();
            ind.ToTreeAttributes(saved);

            int AgeAfter(double hoursAway, bool oldSave)
            {
                BlockPos p = At(9, 1, 0);
                World.BlockAccessor.SetBlock(0, p);
                World.BlockAccessor.SetBlock(GetBlock("industrialapiary").Id, p);
                var tree = (TreeAttribute)saved.Clone();
                tree.SetInt("posx", p.X); tree.SetInt("posy", p.InternalY); tree.SetInt("posz", p.Z);
                tree.SetDouble("lastHours", World.Calendar.TotalHours - hoursAway);
                if (oldSave) tree.RemoveAttribute("lastRate");
                var be = (BlockEntityIndustrialApiary)World.BlockAccessor.GetBlockEntity(p);
                be.FromTreeAttributes(tree, World);
                be.TickForTest(0.5f);
                int age = ItemBee.GetAge(be.Inventory[BlockEntityApiary.QueenSlot].Itemstack);
                be.TickForTest(0.5f);
                Check("after catching up, an apiary without power says so", be.Status == "status-nopower", be.Status);
                return age;
            }

            int expected = (int)(24 * rate / cfg.ApiaryCycleHours);
            int caughtUp = AgeAfter(24, false);
            Check("an industrial apiary catches up on 24 hours away at the rate it ran at", Math.Abs(caughtUp - expected) <= 1 && expected > 10, $"{caughtUp} cycles, expected {expected}");
            Check("an industrial apiary from version 1.0.0 still loads", AgeAfter(24, true) == 0, "made cycles without a saved rate");
            cfg.ClimateUpgradeDegrees = normalDegrees;
        }

        // ---------------------------------------------------------------- reporting

        private void Guard(string what, Action action, bool finishOnError = false)
        {
            try { action(); }
            catch (Exception e)
            {
                Fail(what, "exception: " + e);
                if (finishOnError) Finish();
            }
        }

        private void Check(string name, bool ok, string detail)
        {
            if (ok) Pass(name); else Fail(name, detail);
        }

        private void Pass(string name)
        {
            passed++;
            Add("PASS " + name);
        }

        private void Fail(string name, string detail)
        {
            failed++;
            Add($"FAIL {name}: {detail}");
        }

        private void Add(string line)
        {
            lines.Add(line);
            log.Notification("[selftest] " + line);
        }

        private void Finish()
        {
            if (finished) return;
            finished = true;
            Add($"DONE {passed} passed, {failed} failed (game {GameVersion.OverallVersion})");
            try
            {
                string dir = Path.Combine(GamePaths.DataPath, "ModData", M);
                Directory.CreateDirectory(dir);
                File.WriteAllLines(Path.Combine(dir, "selftest.txt"), lines);
            }
            catch (Exception e)
            {
                log.Error("[selftest] could not write selftest.txt: {0}", e);
            }
        }
    }
}

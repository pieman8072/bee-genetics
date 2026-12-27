using System;
using System.Collections.Generic;
using System.Linq;
using Vintagestory.API.Common;
using Vintagestory.API.Datastructures;

namespace BeeGenetics
{
    /// <summary>Item checks used by the slot filters.</summary>
    public static class BeeItems
    {
        public static bool Is(ItemStack s, string path) =>
            s?.Collectible?.Code != null && s.Collectible.Code.Domain == BeeGeneticsModSystem.ModId && s.Collectible.Code.Path == path;

        public static bool IsMutagen(ItemStack s) => Is(s, "mutagen");
        public static bool IsRoyalJelly(ItemStack s) => Is(s, "royaljelly");

        public static readonly string[] UpgradeKinds = { "production", "lifespan", "mutation", "climate", "automation" };

        public static string UpgradeKind(ItemStack s)
        {
            if (s?.Collectible?.Code == null || s.Collectible.Code.Domain != BeeGeneticsModSystem.ModId) return null;
            string p = s.Collectible.Code.Path;
            return p.StartsWith("upgrade-") ? p.Substring("upgrade-".Length) : null;
        }

        public static int MaxUpgrades(string kind) => kind == "automation" ? 1 : kind == "production" ? 8 : 4;
    }

    /// <summary>A machine that runs one timed job at a time while powered.</summary>
    public abstract class BlockEntityJobMachine : BlockEntityBeeMachine
    {
        protected abstract float JobSeconds { get; }

        /// <summary>Lang key of what stops the job (missing input, full output...), or null if it can run.</summary>
        public abstract string Blocked();

        /// <summary>Finish the job: take the inputs, put the result in the output.</summary>
        protected abstract void Complete();

        protected override void MachineTick(float dt) => RunJob(dt, JobSeconds, Blocked, Complete);

        /// <summary>Runs the job straight away if it can run (self-test and admin use). Returns whether it ran.</summary>
        public bool ProcessNow()
        {
            if (Blocked() != null) return false;
            Complete();
            return true;
        }

        protected ItemSlot Slot(int i) => inventory[i];

        protected static ItemSlot Output(InventoryBase self) => new ItemSlotOutput(self);
    }

    // ------------------------------------------------------------------ apiaries

    /// <summary>
    /// Wooden apiary. A princess and a drone mate into a queen; the queen works one cycle every few game hours while
    /// the climate suits her, makes her species' products, and when her lifespan is over leaves a princess and
    /// drones whose genes mix both parents (with a chance of mutating into a new species).
    /// </summary>
    public class BlockEntityApiary : BlockEntityBeeMachine
    {
        public const int QueenSlot = 0, DroneSlot = 1, FirstOutput = 2, OutputCount = 9;
        public const double MaxCatchUpHours = 72;

        protected double lastHours = -1;
        protected float cycleProgress;

        /// <summary>The rate it last ran at. Saved, for catching up on the time nobody was near.</summary>
        private float lastRate;
        private float loadedSeconds;
        /// <summary>How long an axle may take to get going after the machine is loaded, before no power counts as no power.</summary>
        private const float SpinUpSeconds = 30;

        public override string MachineKey => "apiary";
        public override bool NeedsPower => false;
        protected virtual int UpgradeSlotCount => 0;
        protected override int SlotCount => FirstOutput + OutputCount + UpgradeSlotCount;
        public int FirstUpgrade => FirstOutput + OutputCount;

        /// <summary>How fast cycles run here compared to the wooden apiary (0 = stopped).</summary>
        public virtual float CycleRate => 1f;

        protected override ItemSlot CreateSlot(int id, InventoryBase self)
        {
            if (id == QueenSlot) return new ItemSlotFiltered(self, s => ItemBee.IsBee(s, ItemBee.Princess) || ItemBee.IsBee(s, ItemBee.Queen), 1);
            if (id == DroneSlot) return new ItemSlotFiltered(self, s => ItemBee.IsBee(s, ItemBee.Drone));
            if (id < FirstOutput + OutputCount) return new ItemSlotOutput(self);
            return new ItemSlotFiltered(self, s => BeeItems.UpgradeKind(s) != null, 4);
        }

        public override MachineGuiSlot[] GuiSlots
        {
            get
            {
                var list = new List<MachineGuiSlot>
                {
                    new MachineGuiSlot(QueenSlot, 0, 0, "slot-queen"),
                    new MachineGuiSlot(DroneSlot, 0, 75, "slot-drone")
                };
                for (int i = 0; i < OutputCount; i++)
                {
                    list.Add(new MachineGuiSlot(FirstOutput + i, 120 + (i % 3) * 52, (i / 3) * 52, i == 0 ? "slot-products" : null));
                }
                for (int i = 0; i < UpgradeSlotCount; i++)
                {
                    list.Add(new MachineGuiSlot(FirstUpgrade + i, 300 + (i % 2) * 52, (i / 2) * 75, i == 0 ? "slot-upgrades" : null));
                }
                return list.ToArray();
            }
        }

        /// <summary>Upgrades of one kind in the upgrade slots (capped).</summary>
        public int Upgrades(string kind)
        {
            int n = 0;
            for (int i = FirstUpgrade; i < inventory.Count; i++)
            {
                ItemStack s = inventory[i].Itemstack;
                if (BeeItems.UpgradeKind(s) == kind) n += s.StackSize;
            }
            return Math.Min(n, BeeItems.MaxUpgrades(kind));
        }

        public float CurrentTemperature()
        {
            return Api.World.BlockAccessor.GetClimateAt(Pos, EnumGetClimateMode.NowValues)?.Temperature ?? 15f;
        }

        protected override void MachineTick(float dt)
        {
            double now = Api.World.Calendar.TotalHours;
            if (lastHours < 0) lastHours = now;
            double hours = Math.Min(Math.Max(0, now - lastHours), MaxCatchUpHours);
            lastHours = now;
            // The first tick covers the time nobody was near. Mechanical power starts from standstill whenever it is loaded,
            // so that time counts at the rate the apiary ran at before.
            float rate = loadedSeconds == 0 && lastRate > 0 ? lastRate : CycleRate;
            loadedSeconds += Math.Max(dt, 0.001f);
            Step(hours * rate, CurrentTemperature(), rate > 0);

            float rateNow = CycleRate;
            if (rateNow > 0 || loadedSeconds > SpinUpSeconds)
            {
                bool started = rateNow > 0, wasRunning = lastRate > 0;
                lastRate = rateNow;
                if (started != wasRunning) MarkDirty();
            }
        }

        /// <summary>Mates a princess with a drone if both are in place. Returns whether it did.</summary>
        public bool TryMate()
        {
            ItemSlot q = inventory[QueenSlot], d = inventory[DroneSlot];
            if (!ItemBee.IsBee(q.Itemstack, ItemBee.Princess) || !ItemBee.IsBee(d.Itemstack, ItemBee.Drone)) return false;
            ItemStack queen = ItemBee.Create(Api.World, ItemBee.Queen, ItemBee.GetGenome(q.Itemstack), ItemBee.GetGenome(d.Itemstack));
            if (queen == null) return false;
            q.Itemstack = queen;
            q.MarkDirty();
            d.TakeOut(1);
            d.MarkDirty();
            return true;
        }

        /// <summary>Advances the apiary by <paramref name="hours"/> game hours at the given temperature.</summary>
        public void Step(double hours, float temperature, bool running = true)
        {
            TryMate();
            ItemStack q = inventory[QueenSlot].Itemstack;
            if (!ItemBee.IsBee(q, ItemBee.Queen))
            {
                Status = q == null ? "status-noqueen" : "status-nodrone";
                Progress = 0;
                return;
            }
            Genome g = ItemBee.GetGenome(q);
            if (!BeeSpecies.ClimateOk(g, temperature, Upgrades("climate") * BeeGeneticsModSystem.Config.ClimateUpgradeDegrees, out bool cold))
            {
                Status = cold ? "status-toocold" : "status-toohot";
                return;
            }
            if (!HasFreeOutputSlot())
            {
                Status = "status-full";
                return;
            }
            if (!running)
            {
                Status = "status-nopower";
                return;
            }
            Status = "status-working";
            cycleProgress += (float)(hours / Math.Max(0.01, BeeGeneticsModSystem.Config.ApiaryCycleHours));
            int guard = 0;
            while (cycleProgress >= 1f && guard++ < 64)
            {
                if (!HasRoomForCycle())
                {
                    // wait with a finished cycle, instead of throwing things on the ground
                    Status = "status-full";
                    cycleProgress = 1f;
                    break;
                }
                cycleProgress -= 1f;
                if (!DoCycle())
                {
                    cycleProgress = 0;
                    break;
                }
            }
            Progress = Math.Min(1f, cycleProgress);
        }

        /// <summary>Queen lifespan in cycles after lifespan upgrades.</summary>
        public int EffectiveLifespan(ItemStack queen)
        {
            return Math.Max(1, (int)Math.Round(ItemBee.Lifespan(queen) * Math.Pow(0.75, Upgrades("lifespan"))));
        }

        /// <summary>How many of a product a cycle makes on average.</summary>
        private double Expected(BeeProduct p, Genome g)
        {
            return p.Chance * (Alleles.SpeedMultiplier(g.Active(Chromosome.Speed))
                               * (1f + BeeGeneticsModSystem.Config.ProductionUpgradeBonus * Upgrades("production"))
                               * BeeGeneticsModSystem.Config.ProductionMultiplier);
        }

        /// <summary>
        /// Whether the output slots can take everything the queen's next cycle may make. Each of the young counts as a slot
        /// of its own, as bees with different genes don't stack.
        /// </summary>
        public bool HasRoomForCycle()
        {
            ItemStack q = inventory[QueenSlot].Itemstack;
            Genome g = ItemBee.GetGenome(q);
            int needed = 0;
            foreach (BeeProduct p in BeeSpecies.Get(g.Species)?.Products ?? new BeeProduct[0])
            {
                int most = (int)Math.Ceiling(Expected(p, g));
                Item item = most > 0 ? Api.World.GetItem(new AssetLocation(p.Code)) : null;
                if (item != null && RoomInOutputStacks(new ItemStack(item, most)) < most) needed++;
            }
            if (ItemBee.GetAge(q) + 1 >= EffectiveLifespan(q))
            {
                needed += 1 + Alleles.Offspring(g.Active(Chromosome.Fertility));
                if (Upgrades("automation") > 0) needed -= inventory[DroneSlot].Empty ? 2 : 1; // these go straight back in
            }
            return FreeOutputSlots() >= Math.Max(1, needed);
        }

        /// <summary>One cycle: products, ageing, and offspring when the queen's life is over. Returns false if she died.</summary>
        public bool DoCycle()
        {
            ItemSlot slot = inventory[QueenSlot];
            ItemStack q = slot.Itemstack;
            if (!ItemBee.IsBee(q, ItemBee.Queen)) return false;
            Genome g = ItemBee.GetGenome(q);
            BeeSpecies species = BeeSpecies.Get(g.Species);
            Random rnd = Api.World.Rand;

            // On her last cycle the young go in before the products, so the new princess gets the last free slot.
            int age = ItemBee.GetAge(q) + 1;
            ItemBee.SetAge(q, age);
            slot.MarkDirty();
            bool dies = age >= EffectiveLifespan(q);
            if (dies) Die(q);

            foreach (BeeProduct p in species?.Products ?? new BeeProduct[0])
            {
                double expected = Expected(p, g);
                int n = (int)expected + (rnd.NextDouble() < expected - Math.Floor(expected) ? 1 : 0);
                if (n <= 0) continue;
                Item item = Api.World.GetItem(new AssetLocation(p.Code));
                if (item != null) AddOutput(new ItemStack(item, n));
            }

            return !dies;
        }

        private void Die(ItemStack queen)
        {
            Genome mother = ItemBee.GetGenome(queen);
            Genome father = ItemBee.GetMate(queen) ?? mother;
            float mutationMul = BeeGeneticsModSystem.Config.MutationChanceMultiplier
                                * (1f + BeeGeneticsModSystem.Config.MutationUpgradeBonus * Upgrades("mutation"));
            Random rnd = Api.World.Rand;

            ItemStack princess = ItemBee.Create(Api.World, ItemBee.Princess, Genome.Cross(mother, father, rnd, mutationMul, out _));
            var drones = new List<ItemStack>();
            int count = Alleles.Offspring(mother.Active(Chromosome.Fertility));
            for (int i = 0; i < count; i++)
            {
                ItemStack d = ItemBee.Create(Api.World, ItemBee.Drone, Genome.Cross(mother, father, rnd, mutationMul, out _));
                if (d != null) drones.Add(d);
            }

            inventory[QueenSlot].Itemstack = null;
            inventory[QueenSlot].MarkDirty();

            if (Upgrades("automation") > 0)
            {
                // keep breeding: the new princess goes straight back in, with a drone if the drone slot is empty
                inventory[QueenSlot].Itemstack = princess;
                inventory[QueenSlot].MarkDirty();
                princess = null;
                if (inventory[DroneSlot].Empty && drones.Count > 0)
                {
                    inventory[DroneSlot].Itemstack = drones[0];
                    inventory[DroneSlot].MarkDirty();
                    drones.RemoveAt(0);
                }
            }
            AddOutput(princess);
            foreach (ItemStack d in drones) AddOutput(d);
        }

        public override void ToTreeAttributes(ITreeAttribute tree)
        {
            base.ToTreeAttributes(tree);
            tree.SetDouble("lastHours", lastHours);
            tree.SetFloat("cycleProgress", cycleProgress);
            tree.SetFloat("lastRate", lastRate);
        }

        public override void FromTreeAttributes(ITreeAttribute tree, IWorldAccessor worldForResolving)
        {
            base.FromTreeAttributes(tree, worldForResolving);
            lastHours = tree.GetDouble("lastHours", -1);
            cycleProgress = tree.GetFloat("cycleProgress");
            lastRate = tree.GetFloat("lastRate");
        }
    }

    /// <summary>Powered apiary: with power it is always faster than the wooden one, and it has four upgrade slots.</summary>
    public class BlockEntityIndustrialApiary : BlockEntityApiary
    {
        public override string MachineKey => "industrialapiary";
        public override bool NeedsPower => true;
        protected override int UpgradeSlotCount => 4;
        public override float CycleRate => HasPower ? 1f + Math.Max(0f, WorkSpeed * BeeGeneticsModSystem.Config.IndustrialApiarySpeed) : 0f;
    }

    // ------------------------------------------------------------------ gene machines

    /// <summary>Mutatron: princess + drone + mutagen → a queen of the species their mutation gives.</summary>
    public class BlockEntityMutatron : BlockEntityJobMachine
    {
        public const int PrincessSlot = 0, DroneSlot = 1, MutagenSlot = 2, OutputSlot = 3;
        public override string MachineKey => "mutatron";
        protected override int SlotCount => 4;
        protected override float JobSeconds => BeeGeneticsModSystem.Config.MutatronSeconds;

        protected override ItemSlot CreateSlot(int id, InventoryBase self)
        {
            switch (id)
            {
                case PrincessSlot: return new ItemSlotFiltered(self, s => ItemBee.IsBee(s, ItemBee.Princess), 1);
                case DroneSlot: return new ItemSlotFiltered(self, s => ItemBee.IsBee(s, ItemBee.Drone));
                case MutagenSlot: return new ItemSlotFiltered(self, BeeItems.IsMutagen);
                default: return Output(self);
            }
        }

        public override MachineGuiSlot[] GuiSlots => new[]
        {
            new MachineGuiSlot(PrincessSlot, 0, 0, "slot-princess"),
            new MachineGuiSlot(DroneSlot, 0, 75, "slot-drone"),
            new MachineGuiSlot(MutagenSlot, 120, 0, "slot-mutagen"),
            new MachineGuiSlot(OutputSlot, 240, 37, "slot-output")
        };

        public List<BeeMutation> Options()
        {
            Genome p = ItemBee.GetGenome(Slot(PrincessSlot).Itemstack), d = ItemBee.GetGenome(Slot(DroneSlot).Itemstack);
            return p == null || d == null ? new List<BeeMutation>() : BeeMutation.For(p.Species, d.Species);
        }

        public override string Blocked()
        {
            if (!ItemBee.IsBee(Slot(PrincessSlot).Itemstack, ItemBee.Princess)) return "status-needprincess";
            if (!ItemBee.IsBee(Slot(DroneSlot).Itemstack, ItemBee.Drone)) return "status-needdrone";
            if (!BeeItems.IsMutagen(Slot(MutagenSlot).Itemstack)) return "status-needmutagen";
            if (Options().Count == 0) return "status-nomutation";
            if (!HasFreeOutputSlot()) return "status-full";
            return null;
        }

        protected override void Complete()
        {
            List<BeeMutation> options = Options();
            BeeMutation m = options[Api.World.Rand.Next(options.Count)];
            Genome p = ItemBee.GetGenome(Slot(PrincessSlot).Itemstack).Clone();
            Genome d = ItemBee.GetGenome(Slot(DroneSlot).Itemstack).Clone();
            p.Imprint(Chromosome.Species, m.Result);
            d.Imprint(Chromosome.Species, m.Result);
            ItemStack queen = ItemBee.Create(Api.World, ItemBee.Queen, p, d);
            Slot(PrincessSlot).TakeOut(1);
            Slot(DroneSlot).TakeOut(1);
            Slot(MutagenSlot).TakeOut(1);
            foreach (ItemSlot s in inventory) s.MarkDirty();
            AddOutput(queen);
        }
    }

    /// <summary>Genetic sampler: bee + blank gene sample → a sample of one random gene (the bee is used up).</summary>
    public class BlockEntitySampler : BlockEntityJobMachine
    {
        public const int BeeSlot = 0, BlankSlot = 1, OutputSlot = 2;
        public override string MachineKey => "sampler";
        protected override int SlotCount => 3;
        protected override float JobSeconds => BeeGeneticsModSystem.Config.SamplerSeconds;

        protected override ItemSlot CreateSlot(int id, InventoryBase self)
        {
            switch (id)
            {
                case BeeSlot: return new ItemSlotFiltered(self, s => ItemBee.IsBee(s));
                case BlankSlot: return new ItemSlotFiltered(self, ItemGeneSample.IsBlank);
                default: return Output(self);
            }
        }

        public override MachineGuiSlot[] GuiSlots => new[]
        {
            new MachineGuiSlot(BeeSlot, 0, 0, "slot-bee"),
            new MachineGuiSlot(BlankSlot, 0, 75, "slot-blanksample"),
            new MachineGuiSlot(OutputSlot, 240, 37, "slot-output")
        };

        public override string Blocked()
        {
            if (!ItemBee.IsBee(Slot(BeeSlot).Itemstack)) return "status-needbee";
            if (!ItemGeneSample.IsBlank(Slot(BlankSlot).Itemstack)) return "status-needblank";
            if (!HasFreeOutputSlot()) return "status-full";
            return null;
        }

        protected override void Complete()
        {
            Random rnd = Api.World.Rand;
            Genome g = ItemBee.GetGenome(Slot(BeeSlot).Itemstack);
            Chromosome c = Alleles.All[rnd.Next(Alleles.All.Length)];
            string allele = g.Get(c, rnd.NextDouble() < 0.5);
            Slot(BeeSlot).TakeOut(1);
            Slot(BlankSlot).TakeOut(1);
            foreach (ItemSlot s in inventory) s.MarkDirty();
            AddOutput(ItemGeneSample.Create(Api.World, c, allele));
        }
    }

    /// <summary>Imprinter: writes a gene sample's or template's genes into both alleles of a bee. The sample or template is kept.</summary>
    public class BlockEntityImprinter : BlockEntityJobMachine
    {
        public const int BeeSlot = 0, TemplateSlot = 1, OutputSlot = 2;
        public override string MachineKey => "imprinter";
        protected override int SlotCount => 3;
        protected override float JobSeconds => BeeGeneticsModSystem.Config.ImprinterSeconds;

        protected override ItemSlot CreateSlot(int id, InventoryBase self)
        {
            switch (id)
            {
                case BeeSlot: return new ItemSlotFiltered(self, s => ItemBee.IsBee(s));
                case TemplateSlot: return new ItemSlotFiltered(self, s => ItemGeneSample.IsFilled(s) || ItemGeneTemplate.IsTemplate(s), 1);
                default: return Output(self);
            }
        }

        public override MachineGuiSlot[] GuiSlots => new[]
        {
            new MachineGuiSlot(BeeSlot, 0, 0, "slot-bee"),
            new MachineGuiSlot(TemplateSlot, 0, 75, "slot-template"),
            new MachineGuiSlot(OutputSlot, 240, 37, "slot-output")
        };

        /// <summary>The genes the sample or template in the template slot carries.</summary>
        public static Dictionary<Chromosome, string> GenesOf(ItemStack s)
        {
            if (ItemGeneSample.TryRead(s, out Chromosome c, out string allele) && ItemGeneSample.IsFilled(s))
            {
                return new Dictionary<Chromosome, string> { { c, allele } };
            }
            return ItemGeneTemplate.GetGenes(s);
        }

        public override string Blocked()
        {
            if (!ItemBee.IsBee(Slot(BeeSlot).Itemstack)) return "status-needbee";
            if (GenesOf(Slot(TemplateSlot).Itemstack).Count == 0) return "status-needtemplate";
            if (!HasFreeOutputSlot()) return "status-full";
            return null;
        }

        protected override void Complete()
        {
            ItemStack bee = Slot(BeeSlot).Itemstack.Clone();
            bee.StackSize = 1;
            Genome g = ItemBee.GetGenome(bee).Clone();
            foreach (var kv in GenesOf(Slot(TemplateSlot).Itemstack)) g.Imprint(kv.Key, kv.Value);
            ItemStack result = ItemBee.WithGenome(Api.World, bee, g);
            if (result == null) return;
            Slot(BeeSlot).TakeOut(1);
            Slot(BeeSlot).MarkDirty();
            AddOutput(result);
        }
    }

    /// <summary>Replicator: template (with a species gene) + mutagen → a new drone, or a princess if royal jelly is added.</summary>
    public class BlockEntityReplicator : BlockEntityJobMachine
    {
        public const int TemplateSlot = 0, MutagenSlot = 1, JellySlot = 2, OutputSlot = 3;
        public override string MachineKey => "replicator";
        protected override int SlotCount => 4;
        protected override float JobSeconds => BeeGeneticsModSystem.Config.ReplicatorSeconds;

        protected override ItemSlot CreateSlot(int id, InventoryBase self)
        {
            switch (id)
            {
                case TemplateSlot: return new ItemSlotFiltered(self, ItemGeneTemplate.IsTemplate, 1);
                case MutagenSlot: return new ItemSlotFiltered(self, BeeItems.IsMutagen);
                case JellySlot: return new ItemSlotFiltered(self, BeeItems.IsRoyalJelly);
                default: return Output(self);
            }
        }

        public override MachineGuiSlot[] GuiSlots => new[]
        {
            new MachineGuiSlot(TemplateSlot, 0, 0, "slot-template"),
            new MachineGuiSlot(MutagenSlot, 120, 0, "slot-mutagen"),
            new MachineGuiSlot(JellySlot, 120, 75, "slot-jelly"),
            new MachineGuiSlot(OutputSlot, 240, 37, "slot-output")
        };

        public override string Blocked()
        {
            ItemStack t = Slot(TemplateSlot).Itemstack;
            if (!ItemGeneTemplate.IsTemplate(t)) return "status-needtemplate";
            if (!ItemGeneTemplate.GetGenes(t).ContainsKey(Chromosome.Species)) return "status-nospecies";
            if (!BeeItems.IsMutagen(Slot(MutagenSlot).Itemstack)) return "status-needmutagen";
            if (!HasFreeOutputSlot()) return "status-full";
            return null;
        }

        /// <summary>The genome a template grows into: the species' defaults with the template's genes written over them.</summary>
        public static Genome GenomeFor(Dictionary<Chromosome, string> genes)
        {
            Genome g = Genome.ForSpecies(genes[Chromosome.Species]);
            foreach (var kv in genes) g.Imprint(kv.Key, kv.Value);
            return g;
        }

        protected override void Complete()
        {
            Genome g = GenomeFor(ItemGeneTemplate.GetGenes(Slot(TemplateSlot).Itemstack));
            bool princess = BeeItems.IsRoyalJelly(Slot(JellySlot).Itemstack);
            ItemStack bee = ItemBee.Create(Api.World, princess ? ItemBee.Princess : ItemBee.Drone, g);
            Slot(MutagenSlot).TakeOut(1);
            if (princess) Slot(JellySlot).TakeOut(1);
            foreach (ItemSlot s in inventory) s.MarkDirty();
            AddOutput(bee);
        }
    }

    /// <summary>Every status lang key the machines use (the self-test checks they are all translated).</summary>
    public static class MachineStatus
    {
        public static readonly string[] All =
        {
            "status-idle", "status-working", "status-nopower", "status-full", "status-noqueen", "status-nodrone",
            "status-toocold", "status-toohot", "status-needprincess", "status-needdrone", "status-needmutagen",
            "status-nomutation", "status-needbee", "status-needblank", "status-needtemplate", "status-nospecies"
        };
    }
}

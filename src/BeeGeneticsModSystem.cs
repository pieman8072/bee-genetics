using Vintagestory.API.Common;
using Vintagestory.API.Server;

namespace BeeGenetics
{
    public class BeeGeneticsModSystem : ModSystem
    {
        public const string ModId = "beegenetics";

        /// <summary>Server settings (ModConfig/beegenetics.json). Clients keep the defaults.</summary>
        public static ModConfig Config { get; private set; } = new ModConfig();

        public override void Start(ICoreAPI api)
        {
            base.Start(api);
            api.RegisterItemClass("beegenetics.Bee", typeof(ItemBee));
            api.RegisterItemClass("beegenetics.GeneSample", typeof(ItemGeneSample));
            api.RegisterItemClass("beegenetics.GeneTemplate", typeof(ItemGeneTemplate));
            api.RegisterItemClass("beegenetics.BeeScoop", typeof(ItemBeeScoop));

            api.RegisterBlockClass("beegenetics.Apiary", typeof(BlockApiary));
            api.RegisterBlockClass("beegenetics.Machine", typeof(BlockBeeMachine));

            api.RegisterBlockEntityClass("beegenetics.Apiary", typeof(BlockEntityApiary));
            api.RegisterBlockEntityClass("beegenetics.IndustrialApiary", typeof(BlockEntityIndustrialApiary));
            api.RegisterBlockEntityClass("beegenetics.Mutatron", typeof(BlockEntityMutatron));
            api.RegisterBlockEntityClass("beegenetics.Sampler", typeof(BlockEntitySampler));
            api.RegisterBlockEntityClass("beegenetics.Imprinter", typeof(BlockEntityImprinter));
            api.RegisterBlockEntityClass("beegenetics.Replicator", typeof(BlockEntityReplicator));
        }

        public override void StartServerSide(ICoreServerAPI sapi)
        {
            base.StartServerSide(sapi);
            ModConfig config = null;
            bool unreadable = false;
            try
            {
                config = sapi.LoadModConfig<ModConfig>(ModId + ".json");
            }
            catch (System.Exception e)
            {
                unreadable = true; // keep the file: one typo must not cost the owner all their settings
                Mod.Logger.Warning("Could not read ModConfig/{0}.json, using the defaults: {1}", ModId, e.Message);
            }
            if (config == null)
            {
                config = new ModConfig();
                if (!unreadable) try { sapi.StoreModConfig(config, ModId + ".json"); } catch (System.Exception) { }
            }
            Config = config;

            if (config.SelfTestOnStart)
            {
                Mod.Logger.Notification("SelfTestOnStart is on: the self-test will run once the world is loaded.");
                new SelfTest(sapi, Mod.Logger).Schedule();
            }
        }

        public override void Dispose()
        {
            Config = new ModConfig();
            base.Dispose();
        }
    }

    /// <summary>ModConfig/beegenetics.json on the server.</summary>
    public class ModConfig
    {
        /// <summary>Game hours per queen cycle in a wooden apiary (each cycle makes products and ages the queen by one).</summary>
        public double ApiaryCycleHours { get; set; } = 3;

        /// <summary>The industrial apiary runs this many times faster than a wooden one at power speed 1.</summary>
        public float IndustrialApiarySpeed { get; set; } = 2f;

        /// <summary>All products are multiplied by this.</summary>
        public float ProductionMultiplier { get; set; } = 1f;

        /// <summary>All mutation chances are multiplied by this.</summary>
        public float MutationChanceMultiplier { get; set; } = 1f;

        /// <summary>Extra products per production upgrade (0.25 = +25%).</summary>
        public float ProductionUpgradeBonus { get; set; } = 0.25f;

        /// <summary>Extra mutation chance per mutation upgrade (0.5 = +50%).</summary>
        public float MutationUpgradeBonus { get; set; } = 0.5f;

        /// <summary>°C of extra temperature tolerance per climate upgrade.</summary>
        public float ClimateUpgradeDegrees { get; set; } = 10f;

        /// <summary>Seconds per job at mechanical power speed 1.</summary>
        public float MutatronSeconds { get; set; } = 60f;
        public float SamplerSeconds { get; set; } = 30f;
        public float ImprinterSeconds { get; set; } = 30f;
        public float ReplicatorSeconds { get; set; } = 120f;

        /// <summary>Powered machines work this much faster (or slower) than the times above.</summary>
        public float MachineSpeedMultiplier { get; set; } = 1f;

        /// <summary>Below this network speed powered machines stop.</summary>
        public float MinPowerSpeed { get; set; } = 0.05f;

        /// <summary>Run the self-test after the world loads (only CI turns this on).</summary>
        public bool SelfTestOnStart { get; set; } = false;
    }
}

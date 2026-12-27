using HarmonyLib;
using Vintagestory.API.Common;
using Vintagestory.API.Server;
using Vintagestory.GameContent;

namespace BeeGenetics
{
    public class BeeGeneticsModSystem : ModSystem
    {
        public const string ModId = "beegenetics";

        /// <summary>Server settings (ModConfig/beegenetics.json). Clients keep the defaults.</summary>
        public static ModConfig Config { get; private set; } = new ModConfig();

        /// <summary>Name of the machines' power behaviour in the block types.</summary>
        public const string PowerBehavior = "beegenetics.MPMachine";

        private static Harmony harmony;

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
            api.RegisterBlockEntityBehaviorClass(PowerBehavior, typeof(BEBehaviorBeeMachine));

            // Client and server share one process in single player: patch once.
            if (harmony == null)
            {
                harmony = new Harmony(ModId);
                harmony.PatchAll(typeof(BeeGeneticsModSystem).Assembly);
            }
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
            harmony?.UnpatchAll(ModId);
            harmony = null;
            base.Dispose();
        }
    }

    /// <summary>
    /// The game asks the block before the item in hand, and a skep answers a right-click by jumping into the player's
    /// bag slot. With the bee scoop in hand it lets the scoop have the click, as vanilla does for its beenades.
    /// </summary>
    [HarmonyPatch(typeof(BlockSkep), nameof(BlockSkep.OnBlockInteractStart))]
    public static class PatchSkepInteract
    {
        /// <summary>Whether the skep leaves a right-click to what the player holds (null = empty hand).</summary>
        public static bool LeavesClickTo(CollectibleObject held) => held is ItemBeeScoop;

        public static bool Prefix(IPlayer byPlayer, ref bool __result)
        {
            if (!LeavesClickTo(byPlayer?.InventoryManager?.ActiveHotbarSlot?.Itemstack?.Collectible)) return true;
            __result = false;
            return false;
        }
    }

    /// <summary>ModConfig/beegenetics.json on the server.</summary>
    public class ModConfig
    {
        /// <summary>Game hours per queen cycle in a wooden apiary (each cycle makes products and ages the queen by one).</summary>
        public double ApiaryCycleHours { get; set; } = 3;

        /// <summary>
        /// Extra speed of the industrial apiary per unit of power speed, on top of a wooden apiary's speed. 2 = about twice as
        /// fast as a wooden one on one good windmill (power speed 0.43), three times as fast at power speed 1.
        /// </summary>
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

using System;
using Vintagestory.API.Common;
using Vintagestory.API.MathTools;
using Vintagestory.GameContent;

namespace BeeGenetics
{
    /// <summary>
    /// Right-click a wild beehive or a populated skep to catch its bees: one princess and two drones of the wild
    /// species that fits the local temperature. A wild hive is used up; a skep becomes an empty skep.
    /// </summary>
    public class ItemBeeScoop : Item
    {
        public const int DronesPerCatch = 2;

        /// <summary>Whether this block holds bees the scoop can catch.</summary>
        public static bool IsCatchable(Block block)
        {
            if (block is BlockBeehive) return true;
            return block is BlockSkep && block.Variant["type"] == "populated";
        }

        /// <summary>What the hive turns into once its bees are caught: an empty skep, or air for a wild hive.</summary>
        public static Block EmptiedBlock(IWorldAccessor world, Block hive)
        {
            if (hive is BlockSkep) return world.GetBlock(hive.CodeWithVariant("type", "empty"));
            return world.GetBlock(0);
        }

        /// <summary>The bees in a hive at this temperature.</summary>
        public static ItemStack[] Catch(IWorldAccessor world, float temperature, Random rnd)
        {
            Genome g = Genome.ForSpecies(BeeSpecies.WildSpeciesFor(temperature, rnd));
            return new[]
            {
                ItemBee.Create(world, ItemBee.Princess, g),
                ItemBee.Create(world, ItemBee.Drone, g, null, DronesPerCatch)
            };
        }

        public override void OnHeldInteractStart(ItemSlot slot, EntityAgent byEntity, BlockSelection blockSel, EntitySelection entitySel, bool firstEvent, ref EnumHandHandling handling)
        {
            if (blockSel == null || !firstEvent)
            {
                base.OnHeldInteractStart(slot, byEntity, blockSel, entitySel, firstEvent, ref handling);
                return;
            }
            IWorldAccessor world = byEntity.World;
            BlockPos pos = blockSel.Position;
            Block block = world.BlockAccessor.GetBlock(pos);
            if (!IsCatchable(block))
            {
                base.OnHeldInteractStart(slot, byEntity, blockSel, entitySel, firstEvent, ref handling);
                return;
            }
            IPlayer player = (byEntity as EntityPlayer)?.Player;
            if (player != null && !world.Claims.TryAccess(player, pos, EnumBlockAccessFlags.BuildOrBreak))
            {
                handling = EnumHandHandling.PreventDefault;
                return;
            }
            handling = EnumHandHandling.PreventDefault;
            if (world.Side != EnumAppSide.Server) return;

            float temp = world.BlockAccessor.GetClimateAt(pos, EnumGetClimateMode.NowValues)?.Temperature ?? 15f;
            foreach (ItemStack bees in Catch(world, temp, world.Rand))
            {
                if (bees == null) continue;
                if (player == null || !player.InventoryManager.TryGiveItemstack(bees, true))
                {
                    world.SpawnItemEntity(bees, pos.ToVec3d().Add(0.5, 0.5, 0.5));
                }
            }
            Block emptied = EmptiedBlock(world, block);
            world.BlockAccessor.SetBlock(emptied?.BlockId ?? 0, pos);
            world.PlaySoundAt(new AssetLocation("game:sounds/block/plant"), pos.X + 0.5, pos.Y + 0.5, pos.Z + 0.5, null);
            DamageItem(world, byEntity, slot);
        }
    }
}

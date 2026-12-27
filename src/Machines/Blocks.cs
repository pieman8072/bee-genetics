using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.MathTools;
using Vintagestory.API.Util;
using Vintagestory.GameContent.Mechanics;

namespace BeeGenetics
{
    /// <summary>Right-click opens the machine's dialog (shared by both block classes).</summary>
    internal static class MachineInteraction
    {
        public static bool Open(IWorldAccessor world, IPlayer byPlayer, BlockSelection blockSel)
        {
            if (blockSel == null) return false;
            if (!world.Claims.TryAccess(byPlayer, blockSel.Position, EnumBlockAccessFlags.Use)) return false;
            if (world.BlockAccessor.GetBlockEntity(blockSel.Position) is BlockEntityBeeMachine be)
            {
                return be.OnPlayerRightClick(byPlayer, blockSel);
            }
            return false;
        }

        public static readonly WorldInteraction[] Help =
        {
            new WorldInteraction { ActionLangCode = "beegenetics:blockhelp-open", MouseButton = EnumMouseButton.Right }
        };
    }

    /// <summary>The plain wooden apiary: no power needed.</summary>
    public class BlockApiary : Block
    {
        public override bool OnBlockInteractStart(IWorldAccessor world, IPlayer byPlayer, BlockSelection blockSel)
        {
            return MachineInteraction.Open(world, byPlayer, blockSel) || base.OnBlockInteractStart(world, byPlayer, blockSel);
        }

        public override WorldInteraction[] GetPlacedBlockInteractionHelp(IWorldAccessor world, BlockSelection selection, IPlayer forPlayer)
        {
            return MachineInteraction.Help.Append(base.GetPlacedBlockInteractionHelp(world, selection, forPlayer));
        }
    }

    /// <summary>
    /// Powered machines (industrial apiary, mutatron, sampler, imprinter, replicator). Like the vanilla quern they take
    /// mechanical power from a vertical axle above or below, or from another machine there.
    /// </summary>
    public class BlockBeeMachine : BlockMPBase
    {
        public override bool TryPlaceBlock(IWorldAccessor world, IPlayer byPlayer, ItemStack itemstack, BlockSelection blockSel, ref string failureCode)
        {
            bool ok = base.TryPlaceBlock(world, byPlayer, itemstack, blockSel, ref failureCode);
            if (ok)
            {
                // tryConnect only says there is something to connect to. A machine above may have no power itself, so
                // still try below. Joining one side brings in the other.
                tryConnect(world, byPlayer, blockSel.Position, BlockFacing.UP);
                if (GetNetwork(world, blockSel.Position) == null) tryConnect(world, byPlayer, blockSel.Position, BlockFacing.DOWN);
            }
            return ok;
        }

        public override bool OnBlockInteractStart(IWorldAccessor world, IPlayer byPlayer, BlockSelection blockSel)
        {
            return MachineInteraction.Open(world, byPlayer, blockSel) || base.OnBlockInteractStart(world, byPlayer, blockSel);
        }

        public override WorldInteraction[] GetPlacedBlockInteractionHelp(IWorldAccessor world, BlockSelection selection, IPlayer forPlayer)
        {
            return MachineInteraction.Help.Append(base.GetPlacedBlockInteractionHelp(world, selection, forPlayer));
        }

        public override void DidConnectAt(IWorldAccessor world, BlockPos pos, BlockFacing face)
        {
        }

        public override bool HasMechPowerConnectorAt(IWorldAccessor world, BlockPos pos, BlockFacing face, BlockMPBase forBlock)
        {
            return face == BlockFacing.UP || face == BlockFacing.DOWN;
        }
    }
}

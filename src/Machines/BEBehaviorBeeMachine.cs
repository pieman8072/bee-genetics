using System;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.MathTools;
using Vintagestory.GameContent.Mechanics;

namespace BeeGenetics
{
    /// <summary>
    /// The power input of the bee machines: the vanilla consumer (as in the quern), except that the machine is an
    /// ordinary block that stands still, and that power goes straight through it, so machines can be stacked.
    /// </summary>
    public class BEBehaviorBeeMachine : BEBehaviorMPConsumer
    {
        public BEBehaviorBeeMachine(BlockEntity blockentity) : base(blockentity)
        {
        }

        /// <summary>
        /// No turning part. The vanilla consumer would draw the whole block as one, and it also changes the path in the
        /// block type's own shape: the game then can't find that shape any more when it needs the block's normal model,
        /// for example for the cracks while the block is being broken.
        /// </summary>
        public override CompositeShape Shape
        {
            get => null;
            set { }
        }

        /// <summary>False = the game draws the block's normal model.</summary>
        public override bool OnTesselation(ITerrainMeshPool mesher, ITesselatorAPI tesselator) => false;

        private bool removed;

        /// <summary>The network is found anew while this runs: the machines beyond this one must not be reached any more.</summary>
        public override void OnBlockRemoved()
        {
            removed = true;
            base.OnBlockRemoved();
        }

        /// <summary>Up and down, like a vertical axle (the vanilla consumer is a dead end).</summary>
        public override MechPowerPath[] GetMechPowerExits(MechPowerPath entryDir)
        {
            if (removed || !entryDir.OutFacing.IsVertical) return Array.Empty<MechPowerPath>();
            return new[] { entryDir, entryDir.PropagatedClone(entryDir.OutFacing.Opposite, !entryDir.invert, null, Position) };
        }
    }
}

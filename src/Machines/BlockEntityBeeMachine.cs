using System;
using System.Text;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Config;
using Vintagestory.API.Datastructures;
using Vintagestory.API.MathTools;
using Vintagestory.GameContent;
using Vintagestory.GameContent.Mechanics;

namespace BeeGenetics
{
    /// <summary>Where a slot sits in the machine dialog (pixels), and its label's lang key (or null).</summary>
    public class MachineGuiSlot
    {
        public readonly int Index;
        public readonly double X, Y;
        public readonly string LabelKey;

        public MachineGuiSlot(int index, double x, double y, string labelKey = null)
        {
            Index = index; X = x; Y = y; LabelKey = labelKey;
        }
    }

    /// <summary>A slot that only takes what its filter allows (players can still take anything out).</summary>
    public class ItemSlotFiltered : ItemSlot
    {
        private readonly System.Func<ItemStack, bool> filter;

        public ItemSlotFiltered(InventoryBase inventory, System.Func<ItemStack, bool> filter, int maxStack = 0) : base(inventory)
        {
            this.filter = filter;
            if (maxStack > 0) MaxSlotStackSize = maxStack;
        }

        public bool Accepts(ItemStack stack) => stack != null && filter(stack);

        public override bool CanHold(ItemSlot sourceSlot)
        {
            return Accepts(sourceSlot?.Itemstack) && base.CanHold(sourceSlot);
        }

        public override bool CanTakeFrom(ItemSlot sourceSlot, EnumMergePriority priority = EnumMergePriority.AutoMerge)
        {
            return Accepts(sourceSlot?.Itemstack) && base.CanTakeFrom(sourceSlot, priority);
        }
    }

    /// <summary>
    /// Shared base of the apiaries and the gene machines: an inventory with filtered input slots and output slots,
    /// a status line and progress shown in the dialog, and (for powered machines) a mechanical power consumer.
    /// All the work happens on the server in <see cref="MachineTick"/>.
    /// </summary>
    public abstract class BlockEntityBeeMachine : BlockEntityOpenableContainer
    {
        protected InventoryGeneric inventory;
        protected BEBehaviorMPConsumer mpc;

        /// <summary>Lang key (without domain) of the current status, e.g. "status-working".</summary>
        public string Status { get; protected set; } = "status-idle";
        /// <summary>0..1 progress of the current job or cycle.</summary>
        public float Progress { get; protected set; }

        private string syncedStatus;
        private float syncedProgress = -1;

        public override InventoryBase Inventory => inventory;
        public override string InventoryClassName => "beegenetics-" + MachineKey;

        /// <summary>Short code of the machine, used for its title ("beegenetics:machine-{key}").</summary>
        public abstract string MachineKey { get; }
        protected abstract int SlotCount { get; }
        public abstract MachineGuiSlot[] GuiSlots { get; }

        /// <summary>Whether the machine needs mechanical power to run.</summary>
        public virtual bool NeedsPower => true;

        /// <summary>The network's speed reaching the machine (0 = no power).</summary>
        public float PowerSpeed => mpc?.Network != null ? mpc.TrueSpeed : 0f;

        public bool HasPower => !NeedsPower || PowerSpeed >= BeeGeneticsModSystem.Config.MinPowerSpeed;

        /// <summary>Speed factor for powered work this tick: network speed times the server's machine speed setting.</summary>
        public float WorkSpeed => NeedsPower ? PowerSpeed * BeeGeneticsModSystem.Config.MachineSpeedMultiplier : 1f;

        protected BlockEntityBeeMachine()
        {
            inventory = new InventoryGeneric(SlotCount, null, null, null, (id, self) => CreateSlot(id, self));
        }

        /// <summary>Makes slot <paramref name="id"/>: an <see cref="ItemSlotFiltered"/> for inputs, an <see cref="ItemSlotOutput"/> for outputs.</summary>
        protected abstract ItemSlot CreateSlot(int id, InventoryBase self);

        public override void CreateBehaviors(Block block, IWorldAccessor worldForResolve)
        {
            base.CreateBehaviors(block, worldForResolve);
            mpc = GetBehavior<BEBehaviorMPConsumer>();
        }

        public override void Initialize(ICoreAPI api)
        {
            base.Initialize(api);
            if (api.Side == EnumAppSide.Server)
            {
                RegisterGameTickListener(OnServerTick, 500);
            }
        }

        private void OnServerTick(float dt)
        {
            MachineTick(dt);
            if (Status != syncedStatus || Math.Abs(Progress - syncedProgress) > 0.005f)
            {
                syncedStatus = Status;
                syncedProgress = Progress;
                MarkDirty();
            }
        }

        /// <summary>Server tick (every 0.5 s): do the machine's work and set <see cref="Status"/> and <see cref="Progress"/>.</summary>
        protected abstract void MachineTick(float dt);

        /// <summary>Runs one server tick by hand (self-test).</summary>
        public void TickForTest(float dt) => MachineTick(dt);

        public BEBehaviorMPConsumer PowerConsumer => mpc;

        /// <summary>
        /// Runs a timed job: if <paramref name="blockedStatus"/> returns null the job may run and progress grows with
        /// power; when it reaches 1, <paramref name="complete"/> runs. Missing inputs reset the progress.
        /// </summary>
        protected void RunJob(float dt, float seconds, System.Func<string> blockedStatus, System.Action complete)
        {
            string blocked = blockedStatus();
            if (blocked != null)
            {
                Progress = 0;
                Status = blocked;
                return;
            }
            if (!HasPower)
            {
                Status = "status-nopower";
                return;
            }
            Status = "status-working";
            Progress += dt * WorkSpeed / Math.Max(1f, seconds);
            if (Progress >= 1f)
            {
                Progress = 0;
                complete();
                MarkDirty();
            }
        }

        /// <summary>Puts a stack into the output slots (merging first); what doesn't fit is dropped beside the machine.</summary>
        public void AddOutput(ItemStack stack)
        {
            if (stack == null || stack.StackSize <= 0) return;
            foreach (ItemSlot slot in inventory)
            {
                if (slot is not ItemSlotOutput || slot.Empty) continue;
                int canMerge = MergeRoom(slot, stack);
                if (canMerge <= 0) continue;
                int moved = Math.Min(canMerge, stack.StackSize);
                slot.Itemstack.StackSize += moved;
                stack.StackSize -= moved;
                slot.MarkDirty();
                if (stack.StackSize <= 0) return;
            }
            foreach (ItemSlot slot in inventory)
            {
                if (slot is not ItemSlotOutput || !slot.Empty) continue;
                slot.Itemstack = stack;
                slot.MarkDirty();
                return;
            }
            Api?.World.SpawnItemEntity(stack, Pos.ToVec3d().Add(0.5, 1.1, 0.5));
        }

        /// <summary>Whether at least one output slot is empty.</summary>
        public bool HasFreeOutputSlot() => FreeOutputSlots() > 0;

        public int FreeOutputSlots()
        {
            int free = 0;
            foreach (ItemSlot slot in inventory)
            {
                if (slot is ItemSlotOutput && slot.Empty) free++;
            }
            return free;
        }

        /// <summary>How many of this stack fit onto the stacks already in the output slots.</summary>
        protected int RoomInOutputStacks(ItemStack stack)
        {
            int room = 0;
            foreach (ItemSlot slot in inventory)
            {
                if (slot is ItemSlotOutput && !slot.Empty) room += MergeRoom(slot, stack);
            }
            return room;
        }

        private static int MergeRoom(ItemSlot slot, ItemStack stack)
        {
            CollectibleObject c = slot.Itemstack.Collectible;
            return Math.Max(0, Math.Min(c.GetMergableQuantity(slot.Itemstack, stack, EnumMergePriority.AutoMerge), c.MaxStackSize - slot.StackSize));
        }

        public string StatusText()
        {
            string s = Lang.Get("beegenetics:" + Status);
            if (Status == "status-working" || Progress > 0)
            {
                s += "  " + Lang.Get("beegenetics:info-progress", (int)(Progress * 100));
            }
            return s;
        }

        public string DialogTitle => Lang.Get($"beegenetics:machine-{MachineKey}");

        public override bool OnPlayerRightClick(IPlayer byPlayer, BlockSelection blockSel)
        {
            if (Api.Side == EnumAppSide.Client)
            {
                toggleInventoryDialogClient(byPlayer, () => new GuiDialogBeeMachine(DialogTitle, Inventory, Pos, Api as ICoreClientAPI, this));
            }
            return true;
        }

        public override void ToTreeAttributes(ITreeAttribute tree)
        {
            base.ToTreeAttributes(tree);
            tree.SetString("status", Status);
            tree.SetFloat("progress", Progress);
        }

        public override void FromTreeAttributes(ITreeAttribute tree, IWorldAccessor worldForResolving)
        {
            base.FromTreeAttributes(tree, worldForResolving);
            Status = tree.GetString("status", "status-idle");
            Progress = tree.GetFloat("progress");
            if (worldForResolving.Side == EnumAppSide.Client)
            {
                (invDialog as GuiDialogBeeMachine)?.UpdateStatus();
            }
        }

        public override void GetBlockInfo(IPlayer forPlayer, StringBuilder dsc)
        {
            base.GetBlockInfo(forPlayer, dsc);
            dsc.AppendLine(StatusText());
            if (NeedsPower)
            {
                dsc.AppendLine(mpc?.Network == null
                    ? Lang.Get("beegenetics:info-notconnected")
                    : Lang.Get("beegenetics:info-power", PowerSpeed.ToString("0.00")));
            }
        }
    }
}

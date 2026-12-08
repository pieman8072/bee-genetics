using System.Collections.Generic;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Config;
using Vintagestory.API.MathTools;

namespace BeeGenetics
{
    /// <summary>One dialog for every machine: slots placed by <see cref="BlockEntityBeeMachine.GuiSlots"/>, labels, and a status line.</summary>
    public class GuiDialogBeeMachine : GuiDialogBlockEntity
    {
        private readonly BlockEntityBeeMachine machine;
        private readonly List<string> gridKeys = new List<string>();

        protected override double FloatyDialogPosition => 0.75;

        public GuiDialogBeeMachine(string title, InventoryBase inventory, BlockPos pos, ICoreClientAPI capi, BlockEntityBeeMachine machine)
            : base(title, inventory, pos, capi)
        {
            if (IsDuplicate) return;
            this.machine = machine;
            capi.World.Player.InventoryManager.OpenInventory(Inventory);
            SetupDialog();
        }

        private void SetupDialog()
        {
            double width = 60, height = 60;
            foreach (MachineGuiSlot s in machine.GuiSlots)
            {
                width = System.Math.Max(width, s.X + 60);
                height = System.Math.Max(height, s.Y + 60);
            }
            width = System.Math.Max(width, 300);

            ElementBounds area = ElementBounds.Fixed(0, 0, width, height + 30);
            ElementBounds bgBounds = ElementBounds.Fill.WithFixedPadding(GuiStyle.ElementToDialogPadding);
            bgBounds.BothSizing = ElementSizing.FitToChildren;
            bgBounds.WithChildren(area);

            ElementBounds dialogBounds = ElementStdBounds.AutosizedMainDialog.WithAlignment(EnumDialogArea.RightMiddle)
                .WithFixedAlignmentOffset(-GuiStyle.DialogToScreenPadding, 0);

            ClearComposers();
            GuiComposer c = capi.Gui
                .CreateCompo("beegenetics-machine-" + BlockEntityPosition, dialogBounds)
                .AddShadedDialogBG(bgBounds)
                .AddDialogTitleBar(DialogTitle, () => TryClose())
                .BeginChildElements(bgBounds)
                .AddInset(area, 0, 0f);

            CairoFont labelFont = CairoFont.WhiteSmallText();
            gridKeys.Clear();
            foreach (MachineGuiSlot s in machine.GuiSlots)
            {
                string key = "slot" + s.Index;
                gridKeys.Add(key);
                c.AddItemSlotGrid(Inventory, SendInvPacket, 1, new[] { s.Index }, ElementStdBounds.SlotGrid(EnumDialogArea.None, s.X, s.Y + 18, 1, 1), key);
                if (s.LabelKey != null)
                {
                    c.AddStaticText(Lang.Get("beegenetics:" + s.LabelKey), labelFont, ElementBounds.Fixed(s.X, s.Y, 110, 18));
                }
            }
            c.AddDynamicText(machine.StatusText(), labelFont, ElementBounds.Fixed(5, height + 10, width - 10, 20), "status");
            c.EndChildElements();
            SingleComposer = c.Compose();
        }

        public void UpdateStatus()
        {
            if (!IsOpened()) return;
            SingleComposer?.GetDynamicText("status")?.SetNewText(machine.StatusText());
        }

        private void SendInvPacket(object p)
        {
            capi.Network.SendBlockEntityPacket(BlockEntityPosition.X, BlockEntityPosition.Y, BlockEntityPosition.Z, p);
        }

        public override void OnGuiClosed()
        {
            foreach (string key in gridKeys)
            {
                SingleComposer?.GetSlotGrid(key)?.OnGuiClosed(capi);
            }
            base.OnGuiClosed();
        }
    }
}

using System;
using System.Collections.Generic;
using System.Linq;
using EFT;
using EFT.InventoryLogic;

namespace OutfitManager
{
    internal sealed class FittingGear
    {
        private sealed class Choices
        {
            internal readonly List<Item> Items = new List<Item> { null };
            readonly HashSet<(MongoID, int)> appearances = new HashSet<(MongoID, int)>();
            internal int Selected;

            internal void Add(Item item)
            {
                // The native icon key includes the visible attachments and toggled or folded state.
                if (appearances.Add((item.TemplateId, IconsHash.GetItemHash(item))))
                    Items.Add(item);
            }
        }

        private readonly InventoryEquipment equipment;
        private readonly Dictionary<EquipmentSlot, Choices> choices = new Dictionary<EquipmentSlot, Choices>();

        internal FittingGear(Profile profile)
        {
            equipment = profile.Inventory.Equipment;
            var owned = equipment.GetAllItems();
            var stash = profile.Inventory.Stash;
            if (stash != null)
                owned = owned.Concat(stash.GetAllItems());
            var items = owned.Where(item => item != equipment && item != stash).ToList();

            foreach (var name in InventoryEquipment.AllVisualSlotNames)
            {
                var slot = equipment.GetSlot(name);
                var options = new Choices();
                choices.Add(name, options);
                var worn = slot?.ContainedItem;
                if (worn != null)
                {
                    options.Add(worn);
                    options.Selected = 1;
                }
                if (slot == null)
                    continue;
                var candidates = items.Where(item => item != worn && slot.CheckCompatibility(item))
                    .OrderBy(item => item.ShortName.Localized(), StringComparer.CurrentCultureIgnoreCase);
                foreach (var item in candidates)
                    options.Add(item);
            }
        }

        internal IEnumerable<Item> IncludeAvailable(EquipmentSlot slot,IEnumerable<Item> items)
        {
            var options=choices[slot];
            foreach (var item in items)
                options.Add(item);
            return Available(slot);
        }

        internal IEnumerable<Item> Available(EquipmentSlot slot) => choices[slot].Items.Skip(1);
        internal int IndexOf(EquipmentSlot slot,Item item) => choices[slot].Items.IndexOf(item);
        internal int Selected(EquipmentSlot slot) => choices[slot].Selected;
        internal Item ItemAt(EquipmentSlot slot,int index) => choices[slot].Items[index];

        internal void Select(EquipmentSlot slot, int index)
        {
            var options = choices[slot];
            if (index >= 0 && index < options.Items.Count)
                options.Selected = index;
        }

        internal InventoryEquipment Build(bool visible)
        {
            var preview = new InventoryEquipment(MongoID.Generate(), (InventoryEquipmentTemplate)equipment.Template);
            if (visible)
            {
                foreach (var slot in InventoryEquipment.AllVisualSlotNames)
                {
                    var source = choices.TryGetValue(slot, out var options)
                        ? options.Items[options.Selected] : equipment.GetSlot(slot)?.ContainedItem;
                    // Adding an item sets its inventory address. Only detached visual clones enter the preview.
                    if (source != null)
                        preview.GetSlot(slot).AddWithoutRestrictions(source.CloneVisibleItem());
                }
            }
            return preview;
        }
    }
}

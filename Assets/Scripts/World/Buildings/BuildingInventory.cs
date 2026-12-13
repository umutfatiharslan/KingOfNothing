using System;
using System.Collections.Generic;
using UnityEngine;

namespace KingOfNothing.World.Buildings
{
    /// <summary>
    /// Food of one kind made at one time (Zaman 3.8): its remaining fresh days and the cook's bonuses (Baking:
    /// satiety, Feast Table). Rotten food fills half and only Iron Stomach eats it.
    /// </summary>
    [Serializable]
    public class FoodBatch
    {
        public int count;
        public float daysLeft;
        public float satietyBonus;
        public bool feast;
        public bool rotten;

        public FoodBatch Clone() => (FoodBatch)MemberwiseClone();
    }

    [Serializable]
    public class InventorySlot
    {
        public SpawnableDefinition item;
        public int count;
        [Tooltip("Spoiling food: the portions by freshness (their counts add up to count).")]
        public List<FoodBatch> batches = new List<FoodBatch>();

        /// <summary>Fresh days of the portion that spoils first (-1 = does not spoil).</summary>
        public float SoonestDays
        {
            get
            {
                float best = -1f;
                foreach (var b in batches)
                    if (b.count > 0 && !b.rotten && (best < 0f || b.daysLeft < best)) best = b.daysLeft;
                return best;
            }
        }

        public int RottenCount
        {
            get
            {
                int n = 0;
                foreach (var b in batches) if (b.rotten) n += b.count;
                return n;
            }
        }
    }

    /// <summary>
    /// Items stored in a building: a number of slots, each holding one kind of item up to a capacity. Spoiling food
    /// keeps batches with their freshness; eaters take the portion that spoils first.
    /// </summary>
    [Serializable]
    public class BuildingInventory
    {
        [SerializeField] List<InventorySlot> slots = new List<InventorySlot>();
        int slotCount;
        int slotCapacity = 100;

        /// <summary>Finds an item definition by asset name (set by the map generator).</summary>
        public static Func<string, SpawnableDefinition> Resolver;

        public event Action Changed;

        public IReadOnlyList<InventorySlot> Slots => slots;
        public int SlotCount => slotCount;
        public int SlotCapacity => slotCapacity;
        public int UsedSlots => slots.Count;

        public void Configure(int count, int capacity)
        {
            slotCount = Mathf.Max(0, count);
            slotCapacity = Mathf.Max(1, capacity);
        }

        public int Count(SpawnableDefinition item)
        {
            if (item == null) return 0;
            foreach (var s in slots) if (s.item == item) return s.count;
            return 0;
        }

        /// <summary>Portions that are still fresh (not rotten).</summary>
        public int FreshCount(SpawnableDefinition item)
        {
            var slot = Slot(item);
            if (slot == null) return 0;
            return slot.count - slot.RottenCount;
        }

        public InventorySlot Slot(SpawnableDefinition item)
        {
            if (item == null) return null;
            foreach (var s in slots) if (s.item == item) return s;
            return null;
        }

        public int SpaceFor(SpawnableDefinition item)
        {
            if (item == null || slotCount == 0) return 0;
            foreach (var s in slots) if (s.item == item) return Mathf.Max(0, slotCapacity - s.count);
            return slots.Count < slotCount ? slotCapacity : 0;
        }

        /// <summary>Adds items; spoiling food starts fresh (its own fresh days plus a bonus).</summary>
        public int Add(SpawnableDefinition item, int amount, float freshBonusDays = 0f, float satietyBonus = 0f, bool feast = false, float daysLeft = -1f)
        {
            int added = Mathf.Min(Mathf.Max(0, amount), SpaceFor(item));
            if (added <= 0) return 0;
            var slot = slots.Find(s => s.item == item);
            if (slot == null)
            {
                slot = new InventorySlot { item = item };
                slots.Add(slot);
            }
            slot.count += added;
            if (item.Spoils)
            {
                float days = daysLeft >= 0f ? daysLeft : item.FreshDays + freshBonusDays;
                slot.batches.Add(new FoodBatch { count = added, daysLeft = days, satietyBonus = satietyBonus, feast = feast });
            }
            Changed?.Invoke();
            return added;
        }

        /// <summary>The cook's bonuses for the portions just added (the newest batch of the item).</summary>
        public void MarkQuality(SpawnableDefinition item, float satietyBonus, float freshBonusDays, bool feast)
        {
            var slot = Slot(item);
            if (slot == null || slot.batches.Count == 0) return;
            var b = slot.batches[slot.batches.Count - 1];
            b.satietyBonus = Mathf.Max(b.satietyBonus, satietyBonus);
            b.daysLeft += freshBonusDays;
            b.feast |= feast;
        }

        /// <summary>Takes items (fresh portions that spoil first, rotten ones last).</summary>
        public int Take(SpawnableDefinition item, int amount)
        {
            var slot = slots.Find(s => s.item == item);
            if (slot == null || amount <= 0) return 0;
            int taken = Mathf.Min(amount, slot.count);
            slot.count -= taken;
            int left = taken;
            slot.batches.Sort((a, b) => a.rotten != b.rotten ? (a.rotten ? 1 : -1) : a.daysLeft.CompareTo(b.daysLeft));
            for (int i = 0; i < slot.batches.Count && left > 0; i++)
            {
                int t = Mathf.Min(left, slot.batches[i].count);
                slot.batches[i].count -= t;
                left -= t;
            }
            slot.batches.RemoveAll(b => b.count <= 0);
            if (slot.count <= 0) slots.Remove(slot);
            if (taken > 0) Changed?.Invoke();
            return taken;
        }

        /// <summary>Takes one portion to eat: the freshest-to-spoil fresh one, or a rotten one if allowed.</summary>
        public bool TakePortion(SpawnableDefinition item, bool allowRotten, out FoodBatch portion)
        {
            portion = null;
            var slot = Slot(item);
            if (slot == null || slot.count <= 0) return false;
            if (!item.Spoils)
            {
                Take(item, 1);
                portion = new FoodBatch { count = 1 };
                return true;
            }
            FoodBatch best = null;
            foreach (var b in slot.batches)
            {
                if (b.count <= 0 || (b.rotten && !allowRotten)) continue;
                if (best == null || (best.rotten && !b.rotten) || (best.rotten == b.rotten && b.daysLeft < best.daysLeft)) best = b;
            }
            if (best == null) return false;
            best.count--;
            slot.count--;
            portion = best.Clone();
            portion.count = 1;
            slot.batches.RemoveAll(b => b.count <= 0);
            if (slot.count <= 0) slots.Remove(slot);
            Changed?.Invoke();
            return true;
        }

        /// <summary>One day passed: fresh days go down by the season rate; at 0 the portion rots.</summary>
        public bool Spoil(float days, Func<SpawnableDefinition, bool> paused = null)
        {
            bool changed = false;
            foreach (var s in slots)
            {
                if (s.item == null || !s.item.Spoils || (paused != null && paused(s.item))) continue;
                foreach (var b in s.batches)
                {
                    if (b.rotten) continue;
                    b.daysLeft -= days;
                    if (b.daysLeft <= 0f)
                    {
                        b.rotten = true;
                        changed = true;
                    }
                }
            }
            if (changed) Changed?.Invoke();
            return changed;
        }

        public bool HasRotten
        {
            get
            {
                foreach (var s in slots) if (s.RottenCount > 0) return true;
                return false;
            }
        }

        public void Clear()
        {
            if (slots.Count == 0) return;
            slots.Clear();
            Changed?.Invoke();
        }

        // ------------------------------------------------------------------ saving (asset names + counts + batches)

        [Serializable]
        class BatchList
        {
            public List<FoodBatch> b = new List<FoodBatch>();
        }

        public void Save(List<string> items, List<int> counts, List<string> batches = null)
        {
            foreach (var s in slots)
            {
                if (s.item == null || s.count <= 0) continue;
                items.Add(s.item.name);
                counts.Add(s.count);
                batches?.Add(s.batches.Count > 0 ? JsonUtility.ToJson(new BatchList { b = s.batches }) : "");
            }
        }

        public void Load(List<string> items, List<int> counts, List<string> batches = null)
        {
            slots.Clear();
            if (items != null && counts != null)
                for (int i = 0; i < items.Count && i < counts.Count; i++)
                {
                    var item = Resolver != null ? Resolver(items[i]) : null;
                    if (item == null || counts[i] <= 0) continue;
                    var slot = new InventorySlot { item = item, count = counts[i] };
                    string json = batches != null && i < batches.Count ? batches[i] : null;
                    if (!string.IsNullOrEmpty(json))
                    {
                        var list = JsonUtility.FromJson<BatchList>(json);
                        if (list != null && list.b != null) slot.batches.AddRange(list.b);
                    }
                    else if (item.Spoils) slot.batches.Add(new FoodBatch { count = slot.count, daysLeft = item.FreshDays });
                    slots.Add(slot);
                }
            Changed?.Invoke();
        }
    }
}

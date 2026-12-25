using KingOfNothing.Characters;
using KingOfNothing.Economy;
using KingOfNothing.Special;
using KingOfNothing.World;
using KingOfNothing.World.Nature;
using KingOfNothing.World.Objects;
using UnityEngine;

namespace KingOfNothing.Interaction
{
    /// <summary>
    /// The buttons of the character book that belong to other systems: reading a scroll, drinking a Night Lantern
    /// essence, putting a bone down to break it, freeing a slave, renewing a mercenary's contract, Ozan's harp.
    /// </summary>
    public static class BookSetup
    {
        static bool done;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => done = false;

        public static void Ensure()
        {
            if (done) return;
            done = true;
            // Items in the two slots
            BookActions.RegisterItem("Oku", (v, item) => item != null && (item.id == ItemIds.Scroll || item.id == ItemIds.Inscription) && item.scroll > 0,
                (v, item) => ScrollReaderWindow.Open(item.scroll, v, item, v != null && v.Memory.readScrolls.Contains(item.scroll)));
            BookActions.RegisterItem("İç", (v, item) => item != null && item.id == ItemIds.Nectar, (v, item) => NightLantern.Drink(v, item));
            BookActions.RegisterItem("Yere koy", (v, item) => IsBone(item), (v, item) => Bones.PutDown(v, item));
            BookActions.RegisterItem("Ye", (v, item) => v != null && item != null && item.Stackable && FoodOf(item) != null, (v, item) =>
            {
                var food = FoodOf(item);
                if (food == null || v.TakeFrom(item, 1) <= 0) return;
                v.Eat(food);
            });
            BookActions.RegisterItem("Yak", (v, item) => v != null && item != null && C.torchUnlit != null && C.torch != null && item.id == C.torchUnlit.name,
                (v, item) =>
                {
                    if (v.TakeFrom(item, 1) <= 0) return;
                    // the lit torch gets its own slot (its burning time starts now); no room: it goes back
                    if (v.AddStack(C.torch.name, 1) <= 0) v.AddStack(C.torchUnlit.name, 1);
                });
            BookActions.RegisterItem("Yere bırak", (v, item) => item != null && item.Stackable && !IsBone(item), (v, item) => Pockets.DropHere(v, item));
            BookActions.RegisterItem("Depoya koy", (v, item) => item != null && item.Stackable && Pockets.StoreFor(v, item) != null, (v, item) => Pockets.Stock(v, item));
            // The villager
            BookActions.Register("Azat Et", v => v != null && v.IsSlave, RedMerchant.Free, "Zincirleri çözülür; itibar artar. Bazıları köyden ayrılabilir.");
            BookActions.Register("Anlaşmayı zorla boz", v => v != null && v.Origin == VillagerOrigin.StrayWarrior,
                v => StrayWarriors.BreakByForce(v), "Bütün grup krallığa döner: taşıdıkları altın üzerlerinden alınabilir, ama itibar düşer.");
            BookActions.Register("Sözleşmeyi Uzat", v => v != null && v.Origin == VillagerOrigin.Mercenary && v.Memory.renewalOffered,
                v => Mercenaries.Renew(v), "Aynı ücretle üç gün daha kalır.");
            BookActions.Register("Çal", v => v != null && v.IsBard && Ozan.Instance != null && !Ozan.Instance.Playing && Ozan.Instance.Breath > 0f,
                v => Ozan.Instance?.SetPlaying(true), "Ozan arpını çalmaya başlar.");
            BookActions.Register("Sus", v => v != null && v.IsBard && Ozan.Instance != null && Ozan.Instance.Playing,
                v => Ozan.Instance?.SetPlaying(false), "Ozan arpını bırakır; nefesi yeniden dolar.");
        }

        static CharacterSettings C => CharacterSettings.Current;

        static SpawnableDefinition FoodOf(InventoryItem item)
        {
            var def = item != null ? ItemNames.Definition(item.id) : null;
            return def != null && def.IsFood ? def : null;
        }

        static bool IsBone(InventoryItem item)
        {
            if (item == null) return false;
            var def = ItemNames.Definition(item.id);
            return def != null && (def.Kind == WorldObjectKind.Bone || def.Kind == WorldObjectKind.Skull);
        }
    }

    /// <summary>Ozan's breath in his book, under the bars (the harp plays while there is breath).</summary>
    public class OzanBreathSection : IBookSection
    {
        public int Order => 10;
        public bool Visible(Villager v) => v != null && v.IsBard && Ozan.Instance != null;

        public void Draw(Villager v)
        {
            var o = Ozan.Instance;
            if (o == null) return;
            string state = o.Playing ? "çalıyor" : "dinleniyor";
            PaperUi.BarLayout(o.Breath / 100f, PaperUi.BreathColor, $"Nefes · {state}", 16f);
        }
    }
}

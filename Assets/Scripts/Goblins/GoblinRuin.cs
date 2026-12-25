using System;
using System.Collections.Generic;
using KingOfNothing.World;
using KingOfNothing.World.Buildings;
using KingOfNothing.World.Objects;
using UnityEngine;

namespace KingOfNothing.Goblins
{
    /// <summary>The place of a fallen goblin house or watchtower (saved with its camp).</summary>
    [Serializable]
    public class RuinSave
    {
        public int x, y;
        public bool tower;
    }

    /// <summary>
    /// The rubble of a fallen goblin house or watchtower: only a picture (everybody walks over it, nothing can be ordered
    /// on it). It goes when something new is built on the place.
    /// </summary>
    public class GoblinRuin : MonoBehaviour
    {
        public static readonly List<GoblinRuin> All = new List<GoblinRuin>();
        static readonly List<WorldObject> Found = new List<WorldObject>();

        CampData camp;
        RuinSave save;
        RectInt area;
        float nextCheck;

        public bool Tower => save != null && save.tower;
        public Sprite Picture { get; private set; }

        public static GoblinRuin Create(CampData camp, RuinSave save)
        {
            var s = GoblinSettings.Current;
            var sprite = save.tower ? s.towerRuin : s.houseRuin;
            if (sprite == null) return null;
            var def = save.tower ? s.towerDefinition : s.houseDefinition;
            var size = def != null ? def.Footprint : save.tower ? Vector2Int.one : new Vector2Int(2, 2);
            float scale = def != null ? def.VisualScale : 1f, inset = def != null ? def.GroundInset : 0.2f;
            var cell = new Vector2Int(save.x, save.y);
            var ground = WorldObjectFactory.BasePoint(size, cell, Vector2.zero);
            var go = new GameObject(save.tower ? "Goblin Tower Ruin" : "Goblin House Ruin");
            go.transform.position = ground + new Vector2(0f, (sprite.bounds.extents.y - sprite.bounds.center.y - inset) * scale);
            go.transform.localScale = new Vector3(scale, scale, 1f);
            var r = go.AddComponent<SpriteRenderer>();
            r.sprite = sprite;
            r.sortingOrder = MapSorting.Order(ground.x, ground.y);
            var ruin = go.AddComponent<GoblinRuin>();
            ruin.camp = camp;
            ruin.save = save;
            ruin.area = new RectInt(cell, size);
            ruin.Picture = sprite;
            ruin.nextCheck = Time.time + 1f;
            All.Add(ruin);
            return ruin;
        }

        public static void ClearAll()
        {
            foreach (var r in All.ToArray()) if (r != null) Destroy(r.gameObject);
            All.Clear();
        }

        void Update()
        {
            if (Time.time < nextCheck) return;
            nextCheck = Time.time + 1f;
            var map = MapData.Instance;
            if (map == null || !map.IsReady) return;
            Found.Clear();
            map.CollectObjects(area, Found);
            foreach (var o in Found)
            {
                bool built = o is Building || (o is GoblinStructure g && g.IsAlive);
                if (!built) continue;
                camp?.ruins?.Remove(save);
                Destroy(gameObject);
                return;
            }
        }

        void OnDestroy() => All.Remove(this);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => All.Clear();
    }
}

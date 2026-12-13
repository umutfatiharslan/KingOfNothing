using KingOfNothing.Core;
using KingOfNothing.World;
using UnityEngine;

namespace KingOfNothing.Visuals
{
    /// <summary>
    /// Shore water life (Harita ve Dünya): in the 5-cell strip of water along the shore a random splash shows up
    /// every 4-8 seconds in view. Not on the frozen water of Winter. No mechanic.
    /// </summary>
    public class ShoreLife : MonoBehaviour
    {
        const int StripCells = 5;
        float next;
        Camera cam;

        public static ShoreLife Ensure()
        {
            var existing = FindAnyObjectByType<ShoreLife>();
            return existing != null ? existing : new GameObject("Shore Life").AddComponent<ShoreLife>();
        }

        void Update()
        {
            if (Time.time < next) return;
            next = Time.time + Random.Range(4f, 8f);
            if (GameCalendar.IsWinterLike) return;
            var map = MapData.Instance;
            if (cam == null) cam = Camera.main;
            if (map == null || !map.IsReady || cam == null) return;
            float h = cam.orthographicSize, w = h * cam.aspect;
            var c = (Vector2)cam.transform.position;
            for (int tries = 0; tries < 12; tries++)
            {
                var p = c + new Vector2(Random.Range(-w, w), Random.Range(-h, h));
                var cell = MapData.WorldToCell(p);
                if (!map.InBounds(cell) || !map.IsWater(cell) || map.IsBridge(cell)) continue;
                if (map.WaterDepth(cell) > StripCells) continue;
                if (FogOfWar.IsHidden(p)) continue;
                Effects.Play(FxKind.WaterSplash, MapData.CellCenter(cell), Random.Range(0.35f, 0.6f));
                return;
            }
        }
    }
}

using System.Collections.Generic;
using UnityEngine;

namespace KingOfNothing.World.Buildings
{
    /// <summary>
    /// A fence (Çit) or gate (Kapı) piece. Fences stop everybody (their definition is solid); gates let villagers
    /// through (their definition can be walked through) but never animals. Goblins break both (they attack the piece
    /// in their way).
    /// </summary>
    public class FencePiece : BuildingFeature
    {
        public override string Key => "fence";
        public bool IsGate => Host != null && Host.Type == BuildingType.Gate;

        protected override void OnAttached() => Fences.Register(this);

        void OnDestroy() => Fences.Unregister(this);
    }

    /// <summary>Index of fence and gate cells (sheep, goblins and the herding orders ask it).</summary>
    public static class Fences
    {
        static readonly Dictionary<Vector2Int, FencePiece> cells = new Dictionary<Vector2Int, FencePiece>();

        internal static void Register(FencePiece piece)
        {
            if (piece == null || piece.Host == null) return;
            var area = piece.Host.Area;
            for (int y = area.yMin; y < area.yMax; y++)
            for (int x = area.xMin; x < area.xMax; x++)
                cells[new Vector2Int(x, y)] = piece;
        }

        internal static void Unregister(FencePiece piece)
        {
            if (piece == null) return;
            var remove = new List<Vector2Int>();
            foreach (var kv in cells) if (kv.Value == piece || kv.Value == null) remove.Add(kv.Key);
            foreach (var c in remove) cells.Remove(c);
        }

        static FencePiece At(Vector2Int cell)
        {
            if (!cells.TryGetValue(cell, out var piece)) return null;
            if (piece == null || piece.Host == null || piece.Host.IsDepleted || piece.Host.Phase == BuildingPhase.Destroyed) return null;
            // A template does not stop anybody yet
            return piece.Host.IsTemplate ? null : piece;
        }

        /// <summary>Animals never pass a fence or a gate.</summary>
        public static bool BlocksAnimals(Vector2Int cell) => At(cell) != null;

        public static bool IsGate(Vector2Int cell)
        {
            var p = At(cell);
            return p != null && p.IsGate;
        }

        /// <summary>The fence or gate building on the cell (goblins attack it), or null.</summary>
        public static Building PieceAt(Vector2Int cell) => At(cell)?.Host;

        /// <summary>A sheep inside a pen: fences on every side within the radius (used to keep herds home).</summary>
        public static bool Any => cells.Count > 0;
    }
}

using System.IO;
using KingOfNothing.World;
using KingOfNothing.World.Objects;
using UnityEditor;
using UnityEngine;

namespace KingOfNothing.EditorTools
{
    /// <summary>
    /// kon30: the bakery (Fırın) stands on its ground (its picture hung half a cell below it, so workers stood on the
    /// wall), as wide as it is drawn, and its smoke comes out of the chimney; the drawn walls of every building are
    /// measured so that workers stand beside them. Values changed by hand in the Inspector are kept; the measured walls
    /// follow the pictures.
    /// </summary>
    public static partial class DefaultMapAssetsBuilder
    {
        /// <summary>The mouth of the chimney in Fırın.png (pixels from the upper left corner).</summary>
        static readonly Vector2 ChimneyMouth = new Vector2(32.5f, 8f);

        static void BuildKon30(Spawnables s)
        {
            var oven = FindBuilding(s, BuildingType.Furnace);
            if (oven != null && !oven.UsesPlaceholder && oven.FinishedSprite != null)
            {
                bool Old(float value, float old) => overwrite || Mathf.Abs(value - old) < 0.005f;
                if (Old(oven.GroundInset, 0.67f)) oven.EditorSetGroundInset(0.2f);
                if (Old(oven.HitboxSize.x, 1.4f) && Old(oven.HitboxSize.y, 0.8f))
                    oven.EditorSetMovement(false, 1f, new Vector2(2f, 0.9f), new Vector2(0f, -WorldObjectFactory.BaseOffsetY), oven.FadeWhenHidingCharacter);
                if (Old(oven.smokeOffset.x, 0.15f) && Old(oven.smokeOffset.y, 1.3f))
                {
                    var picture = oven.FinishedSprite;
                    float cell = oven.finishedScale / picture.pixelsPerUnit;
                    oven.smokeOffset = new Vector2((ChimneyMouth.x - picture.rect.width * 0.5f) * cell,
                        (picture.rect.height - ChimneyMouth.y) * cell - oven.GroundInset * oven.finishedScale);
                }
                if (Old(oven.smokeInterval, 0.35f)) oven.smokeInterval = 0.22f;
                EditorUtility.SetDirty(oven);
            }
            foreach (var b in s.Buildings)
            {
                if (b == null || b.isBridge || b.UsesPlaceholder) continue;
                b.wallSpan = WallsOf(b.FinishedSprite, b.finishedScale, b.GroundInset);
                foreach (var stage in b.constructionStages) if (stage != null) stage.wallSpan = WallsOf(stage.sprite, stage.scale, stage.groundInset);
                foreach (var stage in b.destroyedStages) if (stage != null) stage.wallSpan = WallsOf(stage.sprite, stage.scale, stage.groundInset);
                EditorUtility.SetDirty(b);
            }
        }

        /// <summary>Left and right edge of the solid pixels (no shadow) in the lowest part of a picture, in cells from its middle.</summary>
        static Vector2 WallsOf(Sprite picture, float scale, float inset)
        {
            const float Height = 0.9f;
            if (picture == null || scale <= 0f) return Vector2.zero;
            string path = AssetDatabase.GetAssetPath(picture);
            if (string.IsNullOrEmpty(path) || !File.Exists(path)) return Vector2.zero;
            var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            try
            {
                if (!texture.LoadImage(File.ReadAllBytes(path))) return Vector2.zero;
                var pixels = texture.GetPixels32();
                float ppu = picture.pixelsPerUnit;
                var r = picture.rect;
                int x0 = Mathf.Max(0, (int)r.xMin), x1 = Mathf.Min(texture.width, (int)r.xMax);
                int y0 = Mathf.Max(0, (int)r.yMin), y1 = Mathf.Min(Mathf.Min(texture.height, (int)r.yMax), (int)(r.yMin + (inset + Height / scale) * ppu));
                int left = int.MaxValue, right = -1;
                for (int y = y0; y < y1; y++)
                for (int x = x0; x < x1; x++)
                {
                    if (pixels[y * texture.width + x].a <= 200) continue;
                    left = Mathf.Min(left, x);
                    right = Mathf.Max(right, x + 1);
                }
                if (right < 0) return Vector2.zero;
                float middle = r.center.x, cell = scale / ppu;
                return new Vector2((left - middle) * cell, (right - middle) * cell);
            }
            finally
            {
                Object.DestroyImmediate(texture);
            }
        }
    }
}

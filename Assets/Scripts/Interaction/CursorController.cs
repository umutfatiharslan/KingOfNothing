using KingOfNothing.Core;
using KingOfNothing.Special;
using KingOfNothing.Units;
using KingOfNothing.Utilities;
using KingOfNothing.World;
using UnityEngine;
using UnityEngine.InputSystem;

namespace KingOfNothing.Interaction
{
    /// <summary>
    /// The mouse pointer (Tiny Swords cursors): the arrow, the hand over something that can be clicked, the stop sign
    /// where a building or a load cannot be put, and four corners around the character, animal or building under it.
    /// </summary>
    public class CursorController : MonoBehaviour
    {
        public enum Look
        {
            System,
            Arrow,
            Hand,
            Blocked,
        }

        const float CheckEvery = 0.05f;
        /// <summary>The corner pictures start this far inside their own cell (cells of the map).</summary>
        const float CornerMargin = 3f / 64f;

        static CursorController instance;
        readonly SpriteRenderer[] corners = new SpriteRenderer[4];
        Camera cam;
        float nextCheck;

        public static Look Current { get; private set; }
        /// <summary>The area inside the corners, or null when they are hidden.</summary>
        public static Rect? Framed { get; private set; }

        static InteractionSettings Settings => MapData.Instance != null ? MapData.Instance.Interaction : InteractionSettings.Fallback;

        public static CursorController Ensure()
        {
            if (instance != null) return instance;
            instance = FindAnyObjectByType<CursorController>();
            if (instance == null) instance = new GameObject("Mouse Pointer").AddComponent<CursorController>();
            return instance;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            instance = null;
            Current = Look.System;
            Framed = null;
        }

        void OnDisable()
        {
            Cursor.SetCursor(null, Vector2.zero, CursorMode.Auto);
            Current = Look.System;
            Framed = null;
        }

        void Update()
        {
            if (Time.unscaledTime < nextCheck) return;
            nextCheck = Time.unscaledTime + CheckEvery;
            var mouse = Mouse.current;
            if (cam == null) cam = Camera.main;
            if (mouse == null || cam == null) return;
            Rect? area = null;
            var look = Decide(mouse, ref area);
            Show(look);
            Frame(area);
        }

        Look Decide(Mouse mouse, ref Rect? area)
        {
            Vector2 screen = mouse.position.ReadValue();
            if (ScreenUi.IsPointerOver(screen) || NewGameFlow.IsOpen) return Look.Arrow;
            if (BuildMenuController.PlacementBlocked || ObjectCommandController.PlacementBlocked) return Look.Blocked;
            // the tools that hold the mouse, and orders nobody hears (Silence)
            if (BuildMenuController.CapturesMouse || ObjectCommandController.CapturesMouse || DevInteractionController.CapturesMouse ||
                Silence.OrdersSilenced || screen.x < 0f || screen.y < 0f || screen.x > Screen.width || screen.y > Screen.height) return Look.Arrow;
            return SelectionManager.ClickableAt(cam.ScreenToWorldPoint(screen), out area) ? Look.Hand : Look.Arrow;
        }

        static void Show(Look look)
        {
            if (look == Current) return;
            Current = look;
            var s = Settings;
            var picture = look == Look.Hand ? s.cursorHand : look == Look.Blocked ? s.cursorBlocked : s.cursorArrow;
            var tip = look == Look.Hand ? s.cursorHandTip : look == Look.Blocked ? s.cursorBlockedTip : s.cursorArrowTip;
            Cursor.SetCursor(picture, picture != null ? tip : Vector2.zero, CursorMode.Auto);
        }

        void Frame(Rect? area)
        {
            var pictures = Settings.cursorCorners;
            bool show = area.HasValue && pictures != null && pictures.Length == 4;
            Framed = show ? area : null;
            float scale = Settings.cursorCornerScale;
            for (int i = 0; i < 4; i++)
            {
                if (corners[i] == null)
                {
                    if (!show) continue;
                    corners[i] = new GameObject("Corner " + i).AddComponent<SpriteRenderer>();
                    corners[i].transform.SetParent(transform, false);
                    corners[i].sortingOrder = short.MaxValue - 40;
                }
                corners[i].enabled = show;
                if (!show) continue;
                var picture = pictures[i];
                corners[i].sprite = picture;
                corners[i].transform.localScale = new Vector3(scale, scale, 1f);
                bool right = i % 2 == 1, bottom = i >= 2;
                var r = area.Value;
                // the outer edge of the drawn corner on the corner of the area
                float inX = (picture.bounds.extents.x - CornerMargin) * scale, inY = (picture.bounds.extents.y - CornerMargin) * scale;
                corners[i].transform.position = new Vector3(right ? r.xMax - inX : r.xMin + inX, bottom ? r.yMin + inY : r.yMax - inY, 0f);
            }
        }
    }
}

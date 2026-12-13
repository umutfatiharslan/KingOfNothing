using UnityEngine;

namespace KingOfNothing.Visuals
{
    /// <summary>
    /// Something a character holds that has no animation yet (water bucket, fishing rod, small harp, torch): its
    /// placeholder square at the hand, drawn just in front of the character. One hand item at a time.
    /// </summary>
    public class HandItem : MonoBehaviour
    {
        PlaceholderVisual visual;
        string shown;
        SpriteRenderer body;

        public static void Show(Component owner, string placeholderId, Vector2 handOffset)
        {
            if (owner == null) return;
            var h = owner.GetComponent<HandItem>();
            if (h == null) h = owner.gameObject.AddComponent<HandItem>();
            h.Set(placeholderId, handOffset);
        }

        public static void Hide(Component owner, string placeholderId = null)
        {
            var h = owner != null ? owner.GetComponent<HandItem>() : null;
            if (h == null || h.visual == null) return;
            if (placeholderId != null && h.shown != placeholderId) return;
            h.visual.SetVisible(false);
            h.shown = null;
        }

        public static bool IsShowing(Component owner, string placeholderId)
        {
            var h = owner != null ? owner.GetComponent<HandItem>() : null;
            return h != null && h.shown == placeholderId;
        }

        void Set(string id, Vector2 offset)
        {
            if (visual == null)
            {
                var go = new GameObject("Hand Item");
                go.transform.SetParent(transform, false);
                visual = PlaceholderVisual.Attach(go, id, 1f, Vector2.zero, false, 2);
                visual.SetLabelVisible(false);
            }
            visual.transform.localPosition = new Vector3(offset.x, offset.y, 0f);
            visual.SetId(id);
            visual.SetLabelVisible(false);
            visual.SetVisible(true);
            shown = id;
            if (body == null)
            {
                var unit = GetComponent<KingOfNothing.Units.Unit>();
                body = unit != null ? unit.Body : null;
            }
        }

        void LateUpdate()
        {
            if (visual == null || shown == null) return;
            // Follow the facing of the body and stay in front of it
            if (body != null)
            {
                var p = visual.transform.localPosition;
                float x = Mathf.Abs(p.x) * (body.flipX ? -1f : 1f);
                visual.transform.localPosition = new Vector3(x, p.y, 0f);
                if (visual.Renderer != null) visual.Renderer.sortingOrder = body.sortingOrder + 2;
                visual.SetVisible(body.enabled);
            }
        }
    }
}

using UnityEngine;

namespace KingOfNothing.Utilities
{
    /// <summary>
    /// IMGUI styles copied from the default skin turn their text white under the mouse (hover / active / focused).
    /// Fix copies the normal text colour into every state, so paper text stays ink-coloured and readable.
    /// </summary>
    public static class UiText
    {
        public static GUIStyle Fix(GUIStyle s)
        {
            if (s == null) return s;
            var c = s.normal.textColor;
            s.hover.textColor = c;
            s.active.textColor = c;
            s.focused.textColor = c;
            s.onNormal.textColor = c;
            s.onHover.textColor = c;
            s.onActive.textColor = c;
            s.onFocused.textColor = c;
            return s;
        }
    }
}

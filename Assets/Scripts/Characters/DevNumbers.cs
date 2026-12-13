using KingOfNothing.Core;
using UnityEngine;

namespace KingOfNothing.Characters
{
    /// <summary>
    /// Numbers over heads (damage, XP, dice) exist only in developer mode; the default mode shows the world through
    /// the feedback language alone (body language, bubbles, tints, effects, journal).
    /// </summary>
    public static class DevNumbers
    {
        public static bool Visible => GameModeManager.IsDeveloperMode;

        public static void Show(Transform owner, string text, Color color, float scale = 1f)
        {
            if (!Visible || owner == null) return;
            FloatingText.Show(owner, text, color, null, scale);
        }
    }
}

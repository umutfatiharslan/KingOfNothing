using UnityEngine;

namespace KingOfNothing.Visuals
{
    /// <summary>
    /// A short, light camera shake (Silence's words, the First Death's Scream). The offset is taken off before the
    /// camera controller moves and put back after it, so the camera never drifts.
    /// </summary>
    [DefaultExecutionOrder(-1000)]
    public class ScreenShake : MonoBehaviour
    {
        static ScreenShake instance;
        float strength;
        float until;
        float duration = 0.01f;
        Vector3 applied;
        Camera cam;

        /// <summary>Shakes the main camera by up to <paramref name="cells"/> for <paramref name="seconds"/> (real time).</summary>
        public static void Shake(float cells, float seconds)
        {
            if (instance == null)
            {
                var go = new GameObject("Screen Shake");
                DontDestroyOnLoad(go);
                instance = go.AddComponent<ScreenShake>();
                go.AddComponent<ScreenShakeApply>().owner = instance;
            }
            instance.strength = Mathf.Max(instance.Remaining, cells);
            instance.duration = Mathf.Max(0.01f, seconds);
            instance.until = Time.unscaledTime + seconds;
        }

        float Remaining => Time.unscaledTime < until ? strength * (until - Time.unscaledTime) / duration : 0f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => instance = null;

        // Before everything else: take the last offset off
        void Update()
        {
            if (cam == null) cam = Camera.main;
            if (cam != null && applied != Vector3.zero) cam.transform.position -= applied;
            applied = Vector3.zero;
        }

        internal void Apply()
        {
            if (cam == null) return;
            float s = Remaining;
            if (s <= 0.0001f) return;
            applied = (Vector3)(Random.insideUnitCircle * s);
            cam.transform.position += applied;
        }
    }

    /// <summary>Puts the shake offset on after the camera controller moved the camera.</summary>
    [DefaultExecutionOrder(1000)]
    public class ScreenShakeApply : MonoBehaviour
    {
        internal ScreenShake owner;

        void LateUpdate()
        {
            if (owner != null) owner.Apply();
        }
    }
}

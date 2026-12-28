using UnityEngine;

namespace CandyKart.UI.Kit
{
    /// <summary>The "press me" breathing on PLAY and RETRY (design-tokens motion.playPulse).</summary>
    [AddComponentMenu("Candy Kart/Kit/Idle Pulse")]
    public sealed class IdlePulse : MonoBehaviour
    {
        [SerializeField] private float periodSeconds = 1.3f;
        [SerializeField] private float peakScale = 1.06f;

        private void OnDisable() => transform.localScale = Vector3.one;

        private void Update()
        {
            if (periodSeconds <= 0f) return;
            float t = Mathf.Sin(Time.unscaledTime * Mathf.PI * 2f / periodSeconds) * 0.5f + 0.5f;
            transform.localScale = Vector3.one * Mathf.Lerp(1f, peakScale, t);
        }
    }
}

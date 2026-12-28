using UnityEngine;

namespace CandyKart.UI.Kit
{
    /// <summary>
    /// Circles its children on a flattened ellipse, dimming the ones at the back - the dizzy stars
    /// over the character on the game-over card.
    /// </summary>
    [AddComponentMenu("Candy Kart/Kit/Orbit Children")]
    public sealed class OrbitChildren : MonoBehaviour
    {
        [SerializeField] private Vector2 radius = new Vector2(80f, 22f);
        [SerializeField] private float degreesPerSecond = 120f;
        [SerializeField, Range(0f, 1f)] private float backScale = 0.7f;

        private void Update()
        {
            int n = transform.childCount;
            if (n == 0) return;
            float baseAngle = Time.unscaledTime * degreesPerSecond;
            for (int i = 0; i < n; i++)
            {
                var child = transform.GetChild(i) as RectTransform;
                if (child == null) continue;
                float a = (baseAngle + 360f * i / n) * Mathf.Deg2Rad;
                child.anchoredPosition = new Vector2(Mathf.Cos(a) * radius.x, Mathf.Sin(a) * radius.y);
                float front = Mathf.Sin(a) * -0.5f + 0.5f; // 1 at the front (lower half of the ellipse)
                child.localScale = Vector3.one * Mathf.Lerp(backScale, 1f, front);
            }
        }
    }
}

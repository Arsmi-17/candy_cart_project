using UnityEngine;

namespace CandyKart.UI.Kit
{
    /// <summary>
    /// The kit's ProgressBar: a track with a fill that grows from the left. The fill is a tiled
    /// candy-stripe image, so it is sized by its anchor rather than by Image.fillAmount, which
    /// would stretch the stripes instead of revealing them.
    /// </summary>
    [ExecuteAlways]
    [AddComponentMenu("Candy Kart/Kit/Progress Bar")]
    public sealed class ProgressBarView : MonoBehaviour
    {
        [SerializeField] private RectTransform fill;
        [SerializeField, Range(0f, 1f)] private float value = 0.6f;

        [Tooltip("Smallest visible fill, so a pill-shaped fill never collapses into a sliver.")]
        [SerializeField, Range(0f, 0.5f)] private float minVisible = 0.08f;

        public float Value
        {
            get => value;
            set { this.value = Mathf.Clamp01(value); Apply(); }
        }

        private void OnEnable() => Apply();

#if UNITY_EDITOR
        private void OnValidate() => Apply();
#endif

        private void Apply()
        {
            if (fill == null) return;
            bool show = value > 0f;
            if (fill.gameObject.activeSelf != show) fill.gameObject.SetActive(show);
            Vector2 max = fill.anchorMax;
            max.x = Mathf.Lerp(minVisible, 1f, value);
            fill.anchorMax = max;
        }
    }
}

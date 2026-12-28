using UnityEngine;

namespace CandyKart.Gameplay
{
    /// <summary>
    /// Stretches a world root sideways to match the window shape, following
    /// <see cref="WorldWidth"/>. Put it on the roots that make up the road: the track,
    /// the gates, the roadside props and the kart.
    ///
    /// Z is deliberately left at 1. The road's tiles, the gaps between gate rows and the
    /// speed they travel at are all measured along Z, and none of them should change
    /// because the window got wider.
    /// </summary>
    [ExecuteAlways]
    public sealed class WorldWidthScaler : MonoBehaviour
    {
        [Tooltip("Scale height with width. On for anything that stands up out of the road " +
                 "- gates, lollipops, the kart - so it keeps its proportions. Off for flat " +
                 "things, where height along Y means nothing.")]
        [SerializeField] private bool scaleHeight = true;

        private float _applied = float.NaN;

        private void OnEnable() => Apply(force: true);

        // Polled rather than driven by an event: the camera solves the width in its own
        // OnEnable, and the order two components wake up in is not something to rely on.
        private void LateUpdate() => Apply(force: false);

        private void Apply(bool force)
        {
            float scale = WorldWidth.Scale;
            if (!force && Mathf.Approximately(scale, _applied)) return;

            _applied = scale;
            transform.localScale = new Vector3(scale, scaleHeight ? scale : 1f, 1f);
        }
    }
}

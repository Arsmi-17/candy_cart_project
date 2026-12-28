using System.Collections;
using UnityEngine;
using CandyKart.Data;

namespace CandyKart.Gameplay
{
    /// <summary>
    /// Repaints the world when the run enters a new zone: the sky gradient, the
    /// hills, the ground, the road and the roadside lollipops. Everything is a tint
    /// on an existing renderer, so a zone change costs nothing but a colour lerp.
    /// </summary>
    public sealed class ZoneDresser : MonoBehaviour
    {
        [Header("Backdrop")]
        [Tooltip("Tall gradient quad standing on the horizon. Top vertex colour is the sky, bottom the horizon haze.")]
        [SerializeField] private SpriteRenderer skyPanel;

        [SerializeField] private SpriteRenderer skyHaze;

        [Tooltip("Three hills behind the horizon, far to near.")]
        [SerializeField] private SpriteRenderer[] hills = new SpriteRenderer[3];

        [Header("Ground")]
        [SerializeField] private SpriteRenderer ground;

        [Header("Road")]
        [SerializeField] private TrackScroller track;

        [Header("Scenery")]
        [SerializeField] private ScenerySpawner scenery;

        [Tooltip("Ground props (grass, bushes, flowers); optional.")]
        [SerializeField] private ScenerySpawner decor;

        [Header("Transition")]
        [Tooltip("Seconds taken to cross-fade into the new zone's palette.")]
        [SerializeField] private float blendSeconds = 1.2f;

        private ZoneDef _current;
        private Coroutine _blend;

        /// <summary>The zone the world is currently painted as.</summary>
        public ZoneDef Current => _current;

        /// <summary>
        /// Paints the world as <paramref name="zone"/>. Instant on a run start,
        /// cross-faded when the run rolls into the next zone mid-flight.
        /// </summary>
        public void Apply(ZoneDef zone, bool instant)
        {
            if (zone == null) return;

            if (_blend != null) { StopCoroutine(_blend); _blend = null; }

            ZoneDef from = _current;
            _current = zone;

            if (instant || from == null || !isActiveAndEnabled)
            {
                Paint(zone, 1f, zone);
                if (track != null) track.RepaintAll(zone);
                if (scenery != null) scenery.Repaint(zone);
                if (decor != null) decor.Repaint(zone);
                return;
            }

            _blend = StartCoroutine(Blend(from, zone));
        }

        private IEnumerator Blend(ZoneDef from, ZoneDef to)
        {
            float elapsed = 0f;
            while (elapsed < blendSeconds)
            {
                elapsed += Time.deltaTime;
                Paint(from, Mathf.Clamp01(elapsed / blendSeconds), to);
                yield return null;
            }

            Paint(to, 1f, to);
            if (track != null) track.RepaintAll(to);
            if (scenery != null) scenery.Repaint(to);
            if (decor != null) decor.Repaint(to);
            _blend = null;
        }

        private void Paint(ZoneDef from, float t, ZoneDef to)
        {
            if (skyPanel != null) skyPanel.color = Color.Lerp(from.SkyTop, to.SkyTop, t);
            if (skyHaze != null) skyHaze.color = Color.Lerp(from.SkyHorizon, to.SkyHorizon, t);
            Color groundColour = Color.Lerp(from.Ground, to.Ground, t);
            if (ground != null) ground.color = groundColour;
            if (track != null) track.SetGrass(groundColour);   // the strips beside the road fade with it

            for (int i = 0; i < hills.Length; i++)
            {
                if (hills[i] == null) continue;
                Color a = ColourAt(from.HillColors, i);
                Color b = ColourAt(to.HillColors, i);
                hills[i].color = Color.Lerp(a, b, t);
            }
        }

        private static Color ColourAt(Color[] set, int index)
        {
            if (set == null || set.Length == 0) return Color.white;
            return set[Mathf.Clamp(index, 0, set.Length - 1)];
        }
    }
}

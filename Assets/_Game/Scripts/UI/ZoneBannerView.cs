using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using CandyKart.Core;
using CandyKart.Data;

namespace CandyKart.UI
{
    /// <summary>
    /// The banner that sweeps across when the run enters a new zone. It slides in from
    /// the left, holds, then slides out to the right - the same move as the mockup's
    /// keyframes - and never blocks input, because it fires mid-run.
    /// </summary>
    public sealed class ZoneBannerView : MonoBehaviour
    {
        [Header("Pieces")]
        [SerializeField] private RectTransform banner;
        [SerializeField] private Image background;
        [SerializeField] private TMP_Text zoneNumberLabel;
        [SerializeField] private TMP_Text zoneNameLabel;

        [Header("Callouts")]
        [Tooltip("Added to the zone chip: every new zone is also a step up in speed.")]
        [SerializeField] private string speedUpSuffix = " - SPEED UP!";
        [SerializeField] private string newBestChip = "RECORD";
        [SerializeField] private string newBestTitle = "NEW BEST!";
        [SerializeField] private Color newBestColour = new Color(0.98f, 0.36f, 0.62f);

        [Header("Timing")]
        [SerializeField] private float slideInSeconds = 0.36f;
        [SerializeField] private float holdSeconds = 1.6f;
        [SerializeField] private float slideOutSeconds = 0.5f;

        [Tooltip("How far off screen the banner starts and finishes, as a fraction of its own width.")]
        [SerializeField] private float travel = 1.4f;

        private Coroutine _playing;
        private bool _newBestPending;

        private void Awake()
        {
            if (banner == null) banner = transform as RectTransform;
            if (banner != null) banner.gameObject.SetActive(false);
        }

        private void OnEnable()
        {
            GameEvents.ZoneEntered += OnZoneEntered;
            GameEvents.NewBestReached += OnNewBest;
            GameEvents.StateChanged += OnStateChanged;
        }

        private void OnDisable()
        {
            GameEvents.ZoneEntered -= OnZoneEntered;
            GameEvents.NewBestReached -= OnNewBest;
            GameEvents.StateChanged -= OnStateChanged;
        }

        private void OnStateChanged(GameState from, GameState to)
        {
            if (to.IsDuringRun()) return;
            // A sweep must not carry over onto the game over card or the menu.
            _newBestPending = false;
            if (_playing != null) StopCoroutine(_playing);
            _playing = null;
            if (banner != null) banner.gameObject.SetActive(false);
        }

        private void OnNewBest(int score)
        {
            // A zone sweep may be up already (the record can fall on a zone gate); go after it.
            if (_playing != null) { _newBestPending = true; return; }
            ShowNewBest();
        }

        private void ShowNewBest()
        {
            _newBestPending = false;
            if (zoneNumberLabel != null) zoneNumberLabel.text = newBestChip;
            if (zoneNameLabel != null) zoneNameLabel.text = newBestTitle;
            if (background != null) background.color = newBestColour;
            _playing = StartCoroutine(Sweep());
        }

        private void OnZoneEntered(int index, ZoneDef zone)
        {
            // Zone 1 is where every run starts; announcing it would just be noise.
            if (index <= 0 || zone == null) return;

            if (zoneNumberLabel != null) zoneNumberLabel.text = $"ZONE {index + 1}{speedUpSuffix}";
            if (zoneNameLabel != null) zoneNameLabel.text = zone.ZoneName;
            if (background != null) background.color = zone.BannerColor;

            if (_playing != null) StopCoroutine(_playing);
            _playing = StartCoroutine(Sweep());
        }

        private IEnumerator Sweep()
        {
            if (banner == null) yield break;

            banner.gameObject.SetActive(true);
            float width = Mathf.Max(banner.rect.width, 100f) * travel;

            yield return Slide(-width, 0f, slideInSeconds, easeOut: true);
            yield return new WaitForSeconds(holdSeconds);
            yield return Slide(0f, width, slideOutSeconds, easeOut: false);

            banner.gameObject.SetActive(false);
            _playing = null;
            if (_newBestPending) ShowNewBest();
        }

        private IEnumerator Slide(float fromX, float toX, float seconds, bool easeOut)
        {
            float elapsed = 0f;
            while (elapsed < seconds)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / seconds);
                float eased = easeOut ? 1f - Mathf.Pow(1f - t, 3f) : t * t;

                Vector2 p = banner.anchoredPosition;
                p.x = Mathf.Lerp(fromX, toX, eased);
                banner.anchoredPosition = p;

                yield return null;
            }

            Vector2 end = banner.anchoredPosition;
            end.x = toX;
            banner.anchoredPosition = end;
        }
    }
}

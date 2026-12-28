using UnityEngine;
using UnityEngine.UI;
using CandyKart.Data;
using CandyKart.Systems;

namespace CandyKart.UI.Kit
{
    /// <summary>
    /// The kart and its driver on a screen (menu and game-over heroes, the shop preview and cards),
    /// stacked from layers so every kart body shares one animated driver (Tools/kart3d):
    ///
    ///   Border   the driver's white sticker border, drawn from the driver sprite by the
    ///            "Candy Kart/Sticker Outline (UI)" shader (a baked one could not follow the arm)
    ///   Back     the body alone, with its own baked border
    ///   Driver   the shared driver loop for the mood
    ///   Front    the body only where it hides the driver
    ///
    /// The renders used a fixed camera; the happy hop and the dizzy roll they used to bake in are
    /// done here, on the Motion rect, about the old camera's centre (KartBodySet.HeroPivot).
    /// </summary>
    [AddComponentMenu("Candy Kart/Kit/Kart Hero View")]
    public sealed class KartHeroView : MonoBehaviour
    {
        [SerializeField] private KartBodySet bodies;

        [Tooltip("The game-over loop (slumped, X eyes) instead of the menu's happy one.")]
        [SerializeField] private bool dizzy;

        [Tooltip("Follow the equipped look and the shop's preview. Off for cards, which pin a look.")]
        [SerializeField] private bool followEquipped = true;

        [Tooltip("Play the driver loop and the hop or roll. Off = a still of frame 0 (shop cards).")]
        [SerializeField] private bool animate = true;

        [Header("Layers")]
        [Tooltip("Moved and turned for the hop / roll; its pivot is the hero pivot.")]
        [SerializeField] private RectTransform motion;
        [SerializeField] private Image border;
        [SerializeField] private Image back;
        [SerializeField] private Image driver;
        [SerializeField] private Image front;
        [SerializeField] private ImageFrameAnimator driverFrames;
        [SerializeField] private KartLookImage backLook;
        [SerializeField] private KartLookImage driverLook;
        [SerializeField] private KartLookImage frontLook;

        [Header("Motion")]
        [SerializeField] private float hopsPerLoop = 2f;
        [SerializeField] private float rollDegrees = 7f;
        [SerializeField] private float rollSwingDegrees = 3f;

        private bool _pinned;
        private KartLookData _pinnedLook;

        private void OnEnable()
        {
            if (followEquipped) KartAppearance.Changed += Apply;
            Apply();
        }

        private void OnDisable()
        {
            KartAppearance.Changed -= Apply;
            if (motion != null)
            {
                motion.anchoredPosition = Vector2.zero;
                motion.localRotation = Quaternion.identity;
            }
        }

        /// <summary>Pins the hero to one look (a shop card showing its own body).</summary>
        public void Show(KartLookData look)
        {
            _pinned = true;
            _pinnedLook = look;
            Apply();
        }

        private void Apply()
        {
            KartLookData look = _pinned ? _pinnedLook : KartAppearance.Current;
            if (bodies != null)
            {
                KartBodySet.BodyArt art = bodies.Find(look.Known ? look.BodyId : StarterItems.Kart);
                if (art != null)
                {
                    if (back != null) back.sprite = art.heroBack;
                    if (front != null) front.sprite = art.heroFront;
                }
                Sprite[] frames = bodies.Driver(dizzy);
                if (driverFrames != null)
                {
                    driverFrames.SetFrames(frames);
                    driverFrames.enabled = animate;
                }
                if (!animate && driver != null && frames.Length > 0) driver.sprite = frames[0];
            }
            if (!look.Known) return;
            if (backLook != null) backLook.Show(look);
            if (driverLook != null) driverLook.Show(look);
            if (frontLook != null) frontLook.Show(look);
        }

        private void LateUpdate()
        {
            if (border != null && driver != null && border.sprite != driver.sprite) border.sprite = driver.sprite;
            if (!animate || motion == null || bodies == null || driverFrames == null) return;

            float phase = driverFrames.Phase * 2f * Mathf.PI;
            if (dizzy)
            {
                motion.anchoredPosition = Vector2.zero;
                motion.localRotation = Quaternion.Euler(0f, 0f, rollDegrees + rollSwingDegrees * Mathf.Sin(phase));
            }
            else
            {
                float scale = bodies.HeroCanvas.y > 0f ? motion.rect.height / bodies.HeroCanvas.y : 1f;
                float hop = bodies.HeroHopPx * scale * Mathf.Abs(Mathf.Sin(phase * hopsPerLoop));
                motion.anchoredPosition = new Vector2(0f, hop);
                motion.localRotation = Quaternion.identity;
            }
        }
    }
}

using UnityEngine;
using CandyKart.Data;
using CandyKart.Systems;

namespace CandyKart.Gameplay
{
    /// <summary>
    /// Dresses the in-game kart in the equipped (or previewed) look. The frames are the detail
    /// pass with the tint mask as a secondary texture, drawn by "Candy Kart/Kart Tint (Sprite)";
    /// this sets the body and helmet colours through a property block, the body's drive loop
    /// (KartBodySet), and the exhaust's particle and colours from the trail. A Party kart is
    /// pinned to its seat's look with <see cref="ShowSeat"/> instead.
    /// </summary>
    [RequireComponent(typeof(SpriteRenderer))]
    public sealed class KartLook : MonoBehaviour
    {
        private static readonly int KartColorId = Shader.PropertyToID("_KartColor");
        private static readonly int HelmetColorId = Shader.PropertyToID("_HelmetColor");

        [Tooltip("The exhaust: its particle and colours follow the trail.")]
        [SerializeField] private ParticleSystem exhaust;

        [Tooltip("Particle used when the trail has none of its own (the starter puffs).")]
        [SerializeField] private Sprite defaultParticle;

        [Tooltip("Every body's drive loop: the equipped body's plays on this renderer.")]
        [SerializeField] private KartBodySet bodies;

        private SpriteRenderer _renderer;
        private MaterialPropertyBlock _block;
        private ShopCatalog.ItemDef _trailShown;
        private KartBodySet.BodyArt _bodyShown;
        private SpriteFrameAnimator _frames;
        private bool _trailApplied;

        private bool _pinned;

        private void Awake() => Init();

        private void Init()
        {
            if (_block != null) return;
            _renderer = GetComponent<SpriteRenderer>();
            _frames = GetComponent<SpriteFrameAnimator>();
            _block = new MaterialPropertyBlock();
        }

        private void OnEnable()
        {
            if (_pinned) return;
            KartAppearance.Changed += ApplyEquipped;
            ApplyEquipped();
        }

        private void OnDisable() => KartAppearance.Changed -= ApplyEquipped;

        /// <summary>Pins this kart to a Party seat's look; it stops following the equipped look.</summary>
        public void ShowSeat(KartLookData look)
        {
            Init();
            _pinned = true;
            KartAppearance.Changed -= ApplyEquipped;
            Apply(look);
        }

        /// <summary>Unpins the seat look and goes back to the equipped one.</summary>
        public void ClearSeat()
        {
            if (!_pinned) return;
            _pinned = false;
            if (isActiveAndEnabled)
            {
                KartAppearance.Changed -= ApplyEquipped;
                KartAppearance.Changed += ApplyEquipped;
                ApplyEquipped();
            }
        }

        private void ApplyEquipped()
        {
            if (!_pinned) Apply(KartAppearance.Current);
        }

        private void Apply(KartLookData look)
        {
            if (!look.Known) return;
            Init();

            _renderer.GetPropertyBlock(_block);
            _block.SetColor(KartColorId, look.Kart);
            _block.SetColor(HelmetColorId, look.Helmet);
            _renderer.SetPropertyBlock(_block);

            KartBodySet.BodyArt art = bodies != null ? bodies.Find(look.BodyId) : null;
            if (art != null && art != _bodyShown && art.driveFrames.Length > 0)
            {
                _bodyShown = art;
                if (_frames != null) _frames.SetFrames(art.driveFrames);
                else _renderer.sprite = art.driveFrames[0];
            }

            if (_trailApplied && look.Trail == _trailShown) return;
            _trailShown = look.Trail;
            _trailApplied = true;
            ApplyTrail(look.Trail);
        }

        /// <summary>A full hue wheel at the colour's own saturation and brightness.</summary>
        private static Gradient Rainbow(Color from)
        {
            Color.RGBToHSV(from, out _, out float s, out float v);
            var keys = new GradientColorKey[7];
            for (int i = 0; i < keys.Length; i++)
            {
                float t = i / (float)(keys.Length - 1);
                keys[i] = new GradientColorKey(Color.HSVToRGB(t * 0.999f, s, v), t);
            }
            var g = new Gradient();
            g.SetKeys(keys, new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) });
            return g;
        }

        private void ApplyTrail(ShopCatalog.ItemDef trail)
        {
            if (exhaust == null || trail == null) return;

            ParticleSystem.MainModule main = exhaust.main;
            main.startColor = trail.rainbow
                ? new ParticleSystem.MinMaxGradient(Rainbow(trail.primary)) { mode = ParticleSystemGradientMode.RandomColor }
                : new ParticleSystem.MinMaxGradient(trail.primary, trail.secondary);

            Sprite particle = trail.particle != null ? trail.particle : defaultParticle;
            ParticleSystem.TextureSheetAnimationModule sheet = exhaust.textureSheetAnimation;
            if (particle == null || !sheet.enabled) return;
            if (sheet.spriteCount > 0 && sheet.GetSprite(0) == particle) return;
            while (sheet.spriteCount > 0) sheet.RemoveSprite(0);
            sheet.AddSprite(particle);
        }
    }
}

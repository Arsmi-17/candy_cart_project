using UnityEngine;
using UnityEngine.UI;
using CandyKart.Data;
using CandyKart.Systems;

namespace CandyKart.UI.Kit
{
    /// <summary>
    /// A kart on a screen (the menu and game-over heroes, shop cards), drawn by
    /// "Candy Kart/Kart Tint (UI)". UI graphics cannot see a sprite's secondary textures, so this
    /// copies the current frame's tint mask onto the Image's own material whenever the sprite
    /// changes (the frame animator flips it), and sets the body and helmet colours.
    ///
    /// By default it shows the equipped look; a shop card calls <see cref="Show"/> to pin a look.
    /// </summary>
    [AddComponentMenu("Candy Kart/Kit/Kart Look Image")]
    [RequireComponent(typeof(Image))]
    public sealed class KartLookImage : MonoBehaviour
    {
        private const string MaskName = "_MaskTex";
        private static readonly int MaskId = Shader.PropertyToID(MaskName);
        private static readonly int KartColorId = Shader.PropertyToID("_KartColor");
        private static readonly int HelmetColorId = Shader.PropertyToID("_HelmetColor");
        private static readonly SecondarySpriteTexture[] Secondary = new SecondarySpriteTexture[4];

        [Tooltip("Material using the Kart Tint (UI) shader. Each image draws with its own copy.")]
        [SerializeField] private Material tintMaterial;

        [Tooltip("Follow the equipped look (and the shop's preview). Off for cards that pin a look.")]
        [SerializeField] private bool followEquipped = true;

        private Image _image;
        private Material _instance;
        private Sprite _maskFor;
        private Texture _mask;
        private bool _pinned;
        private KartLookData _pinnedLook;

        private void Awake()
        {
            _image = GetComponent<Image>();
            if (tintMaterial != null)
            {
                _instance = new Material(tintMaterial) { name = tintMaterial.name + " (instance)" };
                _instance.hideFlags = HideFlags.DontSave;
                _image.material = _instance;
            }
        }

        private void OnDestroy()
        {
            if (_instance != null) Destroy(_instance);
        }

        private void OnEnable()
        {
            if (followEquipped) KartAppearance.Changed += ApplyColours;
            _maskFor = null;
            ApplyColours();
        }

        private void OnDisable()
        {
            KartAppearance.Changed -= ApplyColours;
        }

        /// <summary>Pins this image to one look, e.g. a shop card showing its own item.</summary>
        public void Show(KartLookData look)
        {
            _pinned = true;
            _pinnedLook = look;
            ApplyColours();
        }

        private void LateUpdate()
        {
            if (_instance == null || _image.sprite == _maskFor) return;
            _maskFor = _image.sprite;
            _mask = MaskOf(_maskFor);
            Push(MaskId, _mask);
        }

        private void ApplyColours()
        {
            if (_instance == null) return;
            KartLookData look = _pinned ? _pinnedLook : KartAppearance.Current;
            if (!look.Known) return;
            Push(KartColorId, look.Kart);
            Push(HelmetColorId, look.Helmet);
        }

        // A stencil Mask draws with a copy of the material made once, so write to both.
        private void Push(int id, Color value)
        {
            _instance.SetColor(id, value);
            Material shown = _image.materialForRendering;
            if (shown != null && shown != _instance && shown.HasProperty(id)) shown.SetColor(id, value);
        }

        private void Push(int id, Texture value)
        {
            _instance.SetTexture(id, value);
            Material shown = _image.materialForRendering;
            if (shown != null && shown != _instance && shown.HasProperty(id)) shown.SetTexture(id, value);
        }

        private static Texture MaskOf(Sprite sprite)
        {
            if (sprite == null) return null;
            int count = Mathf.Min(sprite.GetSecondaryTextureCount(), Secondary.Length);
            sprite.GetSecondaryTextures(Secondary);
            for (int i = 0; i < count; i++)
                if (Secondary[i].name == MaskName) return Secondary[i].texture;
            return null;
        }
    }
}

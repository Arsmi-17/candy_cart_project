using UnityEngine;
using UnityEngine.UI;

namespace CandyKart.UI.Kit
{
    /// <summary>
    /// The kit's Toggle look (components.json controls.Toggle): a pill track that is mint when on and
    /// grey when off, with a white knob that slides to whichever end is on.
    /// </summary>
    [RequireComponent(typeof(Toggle))]
    [AddComponentMenu("Candy Kart/Kit/Toggle Switch View")]
    public sealed class ToggleSwitchView : MonoBehaviour
    {
        [SerializeField] private Graphic track;
        [SerializeField] private RectTransform knob;
        [SerializeField] private Color onColour = new Color32(0x43, 0xD9, 0xAD, 0xFF);
        [SerializeField] private Color offColour = new Color32(0xD9, 0xD3, 0xC3, 0xFF);
        [Tooltip("Knob centre distance from the track centre, in reference pixels.")]
        [SerializeField] private float knobTravel = 18f;
        [SerializeField] private float seconds = 0.12f;

        private Toggle _toggle;
        private float _x;

        private void Awake()
        {
            _toggle = GetComponent<Toggle>();
            _toggle.onValueChanged.AddListener(_ => { });
            _x = Target();
            Apply(_x);
        }

        private float Target() => _toggle != null && _toggle.isOn ? knobTravel : -knobTravel;

        private void Update()
        {
            float target = Target();
            if (Mathf.Approximately(_x, target)) return;
            float step = seconds <= 0f ? float.MaxValue : 2f * knobTravel / seconds * Time.unscaledDeltaTime;
            _x = Mathf.MoveTowards(_x, target, step);
            Apply(_x);
        }

        private void Apply(float x)
        {
            if (knob != null) knob.anchoredPosition = new Vector2(x, knob.anchoredPosition.y);
            if (track != null) track.color = _toggle != null && _toggle.isOn ? onColour : offColour;
        }
    }
}

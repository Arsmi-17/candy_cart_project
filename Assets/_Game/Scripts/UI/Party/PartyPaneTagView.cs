using TMPro;
using UnityEngine;
using CandyKart.Systems;
using CandyKart.UI.Kit;

namespace CandyKart.UI.Party
{
    /// <summary>
    /// The seat tag pinned to a top corner of its split-screen pane (BigCountdown, BigRace2): the
    /// driver's head, the player's name and, once the race runs, the gates cleared.
    /// </summary>
    public sealed class PartyPaneTagView : MonoBehaviour
    {
        private const float Inset = 16f;
        private const float Drop = 14f;

        [SerializeField] private RectTransform tagRect;
        [Tooltip("Player text: rich text stays off.")]
        [SerializeField] private TMP_Text nameLabel;
        [SerializeField] private KartHeroView head;
        [Tooltip("The white chip: the count and GATES, sized by its own layout group.")]
        [SerializeField] private RectTransform gatesChip;
        [SerializeField] private TMP_Text gatesLabel;

        private Rect _pane = new Rect(-1f, -1f, 0f, 0f);
        private float _down = -1f;
        private int _gates = -1;
        private string _name;

        private void Awake()
        {
            if (nameLabel != null) nameLabel.richText = false;
        }

        /// <summary>
        /// Pins the tag inside <paramref name="pane"/> (a camera viewport: 0-1, origin bottom-left):
        /// top-left for a pane on the left half, top-right on the right half, lowered by
        /// <paramref name="down"/> pixels where the shared sign would cover it.
        /// </summary>
        public void Place(Rect pane, bool right, float down)
        {
            if (pane == _pane && Mathf.Approximately(down, _down)) return;
            _pane = pane;
            _down = down;
            var anchor = new Vector2(right ? pane.xMax : pane.xMin, pane.yMax);
            tagRect.anchorMin = tagRect.anchorMax = anchor;
            tagRect.pivot = new Vector2(right ? 1f : 0f, 1f);
            tagRect.anchoredPosition = new Vector2(right ? -Inset : Inset, -Drop - down);
        }

        public void SetName(string name, int slot)
        {
            if (ReferenceEquals(name, _name)) return;
            _name = name;
            if (nameLabel != null) nameLabel.text = PartySeatCardView.Display(name, slot);
        }

        public void SetLook(KartLookData look)
        {
            if (head != null) head.Show(look);
        }

        /// <summary>The gates chip; hidden with <paramref name="show"/> false (the countdown).</summary>
        public void SetGates(int gates, bool show)
        {
            if (gatesChip != null && gatesChip.gameObject.activeSelf != show) gatesChip.gameObject.SetActive(show);
            if (!show || gates == _gates || gatesLabel == null) return;
            _gates = gates;
            gatesLabel.SetText("{0}", gates);
        }

        /// <summary>Forgets what it shows, for a new race.</summary>
        public void Clear()
        {
            _pane = new Rect(-1f, -1f, 0f, 0f);
            _gates = -1;
            _name = null;
        }
    }
}

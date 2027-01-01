using TMPro;
using UnityEngine;
using CandyKart.Systems;
using CandyKart.UI.Kit;

namespace CandyKart.UI.Party
{
    /// <summary>
    /// Covers a knocked-out seat's pane (BigRaceOut): the dizzy driver, "NAME IS OUT!", the place
    /// and gates, and the coins and XP the round gave it (the same numbers its phone shows).
    /// </summary>
    public sealed class PartyOutView : MonoBehaviour
    {
        [SerializeField] private RectTransform paneRect;
        [SerializeField] private KartHeroView head;
        [Tooltip("NAME IS OUT! Player text: rich text stays off.")]
        [SerializeField] private TMP_Text titleLabel;
        [SerializeField] private TMP_Text placeLabel;
        [SerializeField] private TMP_Text coinsLabel;
        [SerializeField] private TMP_Text xpLabel;
        [Tooltip("The coins and XP pills, laid left to right after their numbers change.")]
        [SerializeField] private RectTransform coinsPill;
        [SerializeField] private RectTransform xpPill;
        [Tooltip("The title's size for a short name; long names step down so the pane still fits them.")]
        [SerializeField] private float titleSize = 38f;

        private Rect _pane = new Rect(-1f, -1f, 0f, 0f);
        private string _name;
        private bool _satOut;
        private int _place = -1;
        private int _gates = -1;

        private void Awake()
        {
            if (titleLabel != null) titleLabel.richText = false;
        }

        /// <summary>Lays the overlay over <paramref name="pane"/> (a camera viewport, 0-1).</summary>
        public void Place(Rect pane)
        {
            if (pane == _pane) return;
            _pane = pane;
            paneRect.anchorMin = pane.min;
            paneRect.anchorMax = pane.max;
            paneRect.offsetMin = paneRect.offsetMax = Vector2.zero;
        }

        public void SetLook(KartLookData look)
        {
            if (head != null) head.Show(look);
        }

        public void Show(string name, int slot, int place, int gates, bool satOut = false)
        {
            if (!ReferenceEquals(name, _name) || satOut != _satOut)
            {
                _name = name;
                _satOut = satOut;
                _place = _gates = -1;
                string shown = PartySeatCardView.Display(name, slot);
                titleLabel.fontSize = shown.Length <= 6 ? titleSize : Mathf.Max(24f, titleSize * 7f / (shown.Length + 1));
                // Away when the race began: it never raced, so it is away, not out.
                titleLabel.text = shown + (satOut ? " IS AWAY" : " IS OUT!");
            }
            if (place == _place && gates == _gates) return;
            _place = place;
            _gates = gates;
            placeLabel.text = satOut ? "SITTING THIS ONE OUT"
                : place > 0 ? $"{PartyResultsView.Ordinal(place)} \u00B7 {gates} GATES" : $"{gates} GATES";
            PartyReward reward = satOut ? new PartyReward(0, 0) : PartyRewards.For(place, gates);
            coinsLabel.text = "+" + reward.Coins;
            xpLabel.text = "+" + reward.Xp + " XP";
            if (coinsPill != null && xpPill != null) PartyLayout.FromLeft(8f, coinsPill, xpPill);
        }

        public void Clear()
        {
            _pane = new Rect(-1f, -1f, 0f, 0f);
            _name = null;
            _satOut = false;
            _place = _gates = -1;
        }
    }
}

using TMPro;
using UnityEngine;
using UnityEngine.UI;
using CandyKart.Systems;
using CandyKart.UI.Kit;

namespace CandyKart.UI.Party
{
    /// <summary>
    /// One seat on the big screen's lobby (BigLobby) or garage (BigGarage): the seat's name pill,
    /// its driver in the kart it picked, and HOST / JOINED or READY / PICKING. An empty seat shows
    /// the dashed "OPEN" card instead. Nothing here is a button: the phones drive everything.
    /// </summary>
    public sealed class PartySeatCardView : MonoBehaviour
    {
        private static readonly string[] ColourWords = { "RED", "ORANGE", "YELLOW", "GREEN" };

        [SerializeField] private int slot = 1;
        [SerializeField] private GameObject card;
        [SerializeField] private GameObject openSeat;
        [Tooltip("The name in the seat pill. Player text: rich text stays off.")]
        [SerializeField] private TMP_Text nameLabel;
        [SerializeField] private KartHeroView hero;
        [SerializeField] private Image statusFace;
        [SerializeField] private TMP_Text statusLabel;
        [SerializeField] private GameObject statusCheck;

        [Header("Garage only")]
        [SerializeField] private bool garage;
        [Tooltip("The seat-coloured ring around a READY card.")]
        [SerializeField] private GameObject readyRing;
        [SerializeField] private TMP_Text kartLabel;
        [SerializeField] private TMP_Text stateLabel;
        [Tooltip("The two arrows beside PICKING..., a reminder that the phone browses.")]
        [SerializeField] private GameObject arrows;

        [Header("Colours")]
        [SerializeField] private Color hostColour = new Color32(0xFF, 0xD4, 0x3B, 0xFF);
        [SerializeField] private Color joinedColour = new Color32(0x43, 0xD9, 0xAD, 0xFF);
        [SerializeField] private Color pickingColour = new Color32(0xFF, 0xD4, 0x3B, 0xFF);
        [Tooltip("The status sticker of a seat whose phone stepped out of the controls.")]
        [SerializeField] private Color awayColour = new Color32(0xE3, 0xDD, 0xDB, 0xFF);

        private string _name;
        private string _bodyId;
        private PlayerProfile _profile;
        private bool _hasLook;
        private int _state = -1;

        private void Awake()
        {
            if (nameLabel != null) nameLabel.richText = false;
        }

        /// <summary>Shows the seat; a seat nobody has joined shows the open card.</summary>
        public void Show(PartySeat seat, bool host = false)
        {
            bool joined = seat != null && seat.Joined;
            if (card != null && card.activeSelf != joined) card.SetActive(joined);
            if (openSeat != null && openSeat.activeSelf == joined) openSeat.SetActive(!joined);
            if (!joined)
            {
                _name = null;
                _hasLook = false;
                _state = -1;
                return;
            }

            if (!ReferenceEquals(_name, seat.Name))
            {
                _name = seat.Name;
                if (nameLabel != null) nameLabel.text = PillName(seat.Name, slot);
            }

            if (!_hasLook || !ReferenceEquals(_bodyId, seat.BodyId) || !ReferenceEquals(_profile, seat.Profile))
            {
                _hasLook = true;
                _bodyId = seat.BodyId;
                _profile = seat.Profile;
                if (hero != null) hero.Show(KartAppearance.For(seat.Profile, seat.BodyId, SeatColors.For(slot)));
                if (kartLabel != null) kartLabel.text = KartName(seat.BodyId);
            }

            // 0 host, 1 joined, 2 ready, 3 picking, 4 away; the garage adds the kart's state to the key.
            int state = seat.Away ? 4 : garage ? (seat.Ready ? 2 : 3) : (host ? 0 : 1);
            PartyKartState kart = PartyKarts.StateOf(seat.Profile, seat.BodyId);
            int key = state * 4 + (int)kart;
            if (key == _state) return;
            _state = key;

            bool ready = state == 2;
            bool away = state == 4;
            if (statusFace != null) statusFace.color = state == 0 ? hostColour : state == 3 ? pickingColour : away ? awayColour : joinedColour;
            if (statusLabel != null) statusLabel.text = away ? "AWAY" : state == 0 ? "HOST" : state == 1 ? "JOINED" : ready ? "READY" : "PICKING\u2026";
            if (statusCheck != null) statusCheck.SetActive(state == 1 || ready);
            if (readyRing != null) readyRing.SetActive(ready);
            if (arrows != null) arrows.SetActive(garage && !ready && !away);
            // An away seat is still Pocket Console's (only the platform frees it): faded, not open.
            if (card != null)
            {
                var fade = card.GetComponent<CanvasGroup>();
                if (fade == null && away) fade = card.AddComponent<CanvasGroup>();
                if (fade != null) fade.alpha = away ? 0.45f : 1f;
            }
            if (stateLabel != null)
                stateLabel.text = kart == PartyKartState.Free ? "FREE IN PARTY" : kart == PartyKartState.Owned ? "OWNED" : "LOCKED";
        }

        /// <summary>The seat pill: the player's name, or the seat's colour while it only has "P1".</summary>
        public static string PillName(string name, int slot)
        {
            if (string.IsNullOrEmpty(name) || name == "P" + slot)
                return slot >= 1 && slot <= ColourWords.Length ? ColourWords[slot - 1] : "P" + slot;
            return name.ToUpperInvariant();
        }

        /// <summary>A name as the big screen prints it everywhere else: upper case, "P1" when empty.</summary>
        public static string Display(string name, int slot) =>
            string.IsNullOrEmpty(name) ? "P" + slot : name.ToUpperInvariant();

        private static string KartName(string bodyId)
        {
            var item = KartAppearance.Catalog != null ? KartAppearance.Catalog.Find(bodyId) : null;
            return item != null && !string.IsNullOrEmpty(item.displayName) ? item.displayName.ToUpperInvariant() : bodyId;
        }
    }
}

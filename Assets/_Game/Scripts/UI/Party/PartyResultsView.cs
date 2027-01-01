using TMPro;
using UnityEngine;
using CandyKart.Gameplay;
using CandyKart.Systems;

namespace CandyKart.UI.Party
{
    /// <summary>
    /// The round's results on the big screen (BigResults): "NAME WINS!", a podium for the top three
    /// with a crown on 1st, a side card for 4th and the host's PLAY AGAIN / HOME reminder.
    /// </summary>
    public sealed class PartyResultsView : MonoBehaviour
    {
        [Tooltip("NAME WINS! Player text: rich text stays off.")]
        [SerializeField] private TMP_Text titleLabel;
        [Tooltip("1st, 2nd, 3rd and 4th, in place order (the podium draws 2nd, 1st, 3rd).")]
        [SerializeField] private PartyPodiumView[] places = new PartyPodiumView[0];
        [Tooltip("The crown over 1st; hidden after a draw.")]
        [SerializeField] private GameObject crown;
        [Tooltip("HOST PICKS ON THEIR PHONE... Player text: rich text stays off.")]
        [SerializeField] private TMP_Text footerLabel;
        [Tooltip("The footer pill and the SAVED note beside it, centred together.")]
        [SerializeField] private RectTransform footerPill;
        [SerializeField] private RectTransform savedNote;

        private readonly int[] _order = new int[4];

        private void Awake()
        {
            if (titleLabel != null) titleLabel.richText = false;
            if (footerLabel != null) footerLabel.richText = false;
        }

        public static string Ordinal(int place) => place switch
        {
            1 => "1ST",
            2 => "2ND",
            3 => "3RD",
            _ => place + "TH",
        };

        /// <summary>Fills the podium from the finished race and the seats' names.</summary>
        public void Show(PartyLobby lobby, PartyRace race)
        {
            if (lobby == null || race == null) return;
            int count = Mathf.Min(race.PlayerCount, _order.Length);
            for (int i = 0; i < count; i++) _order[i] = i + 1;
            // By place (0 = undecided, last); ties keep seat order.
            for (int i = 1; i < count; i++)
            {
                int slot = _order[i];
                int j = i - 1;
                while (j >= 0 && Rank(race, _order[j]) > Rank(race, slot)) { _order[j + 1] = _order[j]; j--; }
                _order[j + 1] = slot;
            }

            for (int i = 0; i < places.Length; i++)
            {
                bool shown = i < count;
                if (places[i] == null) continue;
                if (places[i].gameObject.activeSelf != shown) places[i].gameObject.SetActive(shown);
                if (!shown) continue;
                int slot = _order[i];
                places[i].Show(lobby.Seat(slot), slot, race.PlaceOf(slot), race.Gates(slot), race.SatOut(slot));
            }

            int winner = race.WinnerSlot;
            if (crown != null) crown.SetActive(winner > 0);
            if (titleLabel != null)
                titleLabel.text = winner > 0 ? PartySeatCardView.Display(lobby.Seat(winner)?.Name, winner) + " WINS!" : "IT'S A DRAW!";
            if (footerLabel != null)
                footerLabel.text = PartySeatCardView.Display(lobby.Seat(lobby.Host)?.Name, lobby.Host) + " PICKS ON THEIR PHONE: PLAY AGAIN OR HOME";
            if (footerPill != null && savedNote != null) PartyLayout.Centre(16f, footerPill, savedNote);
        }

        private static int Rank(PartyRace race, int slot)
        {
            int place = race.PlaceOf(slot);
            return place > 0 ? place : int.MaxValue;
        }
    }
}

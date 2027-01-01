using TMPro;
using UnityEngine;
using UnityEngine.UI;
using CandyKart.Systems;
using CandyKart.UI.Kit;

namespace CandyKart.UI.Party
{
    /// <summary>One place on the results (BigResults): a podium step, or the side card for 4th.</summary>
    public sealed class PartyPodiumView : MonoBehaviour
    {
        [SerializeField] private KartHeroView hero;
        [Tooltip("Tinted the seat's colour; keeps its own alpha (the podium's soft halo, the card's head).")]
        [SerializeField] private Image backdrop;
        [SerializeField] private TMP_Text placeLabel;
        [SerializeField] private Image namePill;
        [Tooltip("Player text: rich text stays off.")]
        [SerializeField] private TMP_Text nameLabel;
        [SerializeField] private TMP_Text gatesLabel;
        [SerializeField] private TMP_Text coinsLabel;
        [SerializeField] private TMP_Text xpLabel;
        [Tooltip("On a podium step the place and the name pill share a row, centred together.")]
        [SerializeField] private bool placeBesideName = true;
        [Tooltip("On a podium step the two reward pills share a row; on the 4th card they stack.")]
        [SerializeField] private bool rewardsInRow = true;

        private void Awake()
        {
            if (nameLabel != null) nameLabel.richText = false;
        }

        public void Show(PartySeat seat, int slot, int place, int gates, bool satOut = false)
        {
            Color seatColour = SeatColors.For(slot);
            if (backdrop != null) backdrop.color = new Color(seatColour.r, seatColour.g, seatColour.b, backdrop.color.a);
            if (namePill != null) namePill.color = seatColour;
            if (nameLabel != null) nameLabel.text = PartySeatCardView.Display(seat?.Name, slot);
            if (placeLabel != null) placeLabel.text = place > 0 ? PartyResultsView.Ordinal(place) : "-";
            if (gatesLabel != null) gatesLabel.text = satOut ? "SAT OUT" : gates == 1 ? "1 GATE" : gates + " GATES";
            // A seat that sat the race out earned nothing (PartyRewards.Earned).
            PartyReward reward = satOut ? new PartyReward(0, 0) : PartyRewards.For(place, gates);
            if (coinsLabel != null) coinsLabel.text = "+" + reward.Coins;
            if (xpLabel != null) xpLabel.text = "+" + reward.Xp + " XP";
            if (hero != null)
                hero.Show(KartAppearance.For(seat?.Profile, seat != null ? seat.BodyId : PartyKarts.Order[0], seatColour));

            if (placeBesideName && placeLabel != null && namePill != null)
                PartyLayout.Centre(10f, placeLabel.rectTransform, PillOf(namePill));
            if (rewardsInRow && coinsLabel != null && xpLabel != null)
                PartyLayout.Centre(6f, PillOf(coinsLabel), PillOf(xpLabel));
        }

        /// <summary>The kit pill (Shadow, Content/...) a face or label belongs to.</summary>
        private static RectTransform PillOf(Component part)
        {
            StickerAutoWidth fit = part.GetComponentInParent<StickerAutoWidth>();
            return fit != null ? (RectTransform)fit.transform : part.transform as RectTransform;
        }
    }

    /// <summary>Lines up pills and labels whose widths follow their text.</summary>
    internal static class PartyLayout
    {
        /// <summary>Centres the items in a row on the parent's centre line, keeping each one's y.</summary>
        public static void Centre(float gap, params RectTransform[] items) => Lay(gap, true, items);

        /// <summary>A row from where the first item's left edge is now, keeping each one's y.</summary>
        public static void FromLeft(float gap, params RectTransform[] items) => Lay(gap, false, items);

        private static void Lay(float gap, bool centred, RectTransform[] items)
        {
            float total = -gap;
            for (int i = 0; i < items.Length; i++) total += Width(items[i]) + gap;
            RectTransform first = items[0];
            float x = centred ? -total / 2f : first.anchoredPosition.x - first.sizeDelta.x * first.pivot.x;
            for (int i = 0; i < items.Length; i++)
            {
                RectTransform item = items[i];
                float w = item.sizeDelta.x;
                item.anchoredPosition = new Vector2(x + w * item.pivot.x, item.anchoredPosition.y);
                x += w + gap;
            }
        }

        /// <summary>Sizes the item to its text now (a pill or a label) and returns its width.</summary>
        private static float Width(RectTransform item)
        {
            StickerAutoWidth fit = item.GetComponent<StickerAutoWidth>();
            if (fit != null) fit.Fit();
            else if (item.TryGetComponent(out TMP_Text label))
                item.sizeDelta = new Vector2(label.GetPreferredValues(label.text).x + 2f, item.sizeDelta.y);
            return item.sizeDelta.x;
        }
    }
}

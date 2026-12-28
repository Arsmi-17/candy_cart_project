using TMPro;
using UnityEngine;
using CandyKart.Data;

namespace CandyKart.Gameplay
{
    /// <summary>
    /// The road sign above a gate row: a cream board with one colour word on it.
    /// The word and the ink it is printed in can disagree - that disagreement is the
    /// whole game, so this view never "helpfully" matches them up.
    /// </summary>
    public sealed class GateSignView : MonoBehaviour
    {
        [SerializeField] private SpriteRenderer board;
        [SerializeField] private TextMeshPro label;

        [Tooltip("Board colour behind the word. Kept pale so any ink stays readable.")]
        [SerializeField] private Color boardColour = new Color(1f, 0.882f, 0.302f);

        [Tooltip("Small caption strip above the word.")]
        [SerializeField] private SpriteRenderer captionStrip;
        [SerializeField] private TextMeshPro caption;

        private void Awake()
        {
            if (board != null) board.color = boardColour;
            if (caption != null) caption.text = "FIND THE COLOR";
        }

        /// <summary>
        /// Prints <paramref name="word"/> in <paramref name="ink"/>. The two come from
        /// different colour definitions whenever the difficulty curve says to lie.
        /// </summary>
        public void Show(CandyColorDef word, CandyColorDef ink)
        {
            gameObject.SetActive(true);
            if (label == null || word == null) return;

            label.text = word.DisplayWord;
            label.color = ink != null ? ink.InkOnSign : word.InkOnSign;
        }

        /// <summary>Takes the sign down once the row has been judged.</summary>
        public void Hide() => gameObject.SetActive(false);
    }
}

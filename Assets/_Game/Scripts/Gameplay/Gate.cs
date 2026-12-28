using UnityEngine;
using CandyKart.Data;

namespace CandyKart.Gameplay
{
    /// <summary>
    /// A single candy archway. The arch sprite is drawn white so it can be tinted to
    /// any candy colour, and the emblem sticker on the keystone says which colour it
    /// is for players who cannot rely on hue alone.
    /// </summary>
    public sealed class Gate : MonoBehaviour
    {
        [Header("Pieces")]
        [Tooltip("The arch itself. Drawn white in the atlas so it tints cleanly.")]
        [SerializeField] private SpriteRenderer arch;

        [Tooltip("Dark opening inside the arch, which gives the sticker its depth.")]
        [SerializeField] private SpriteRenderer opening;

        [Tooltip("Emblem on the keystone: lollipop, mint, lemon and so on.")]
        [SerializeField] private SpriteRenderer emblem;

        private CandyColorDef _colour;

        /// <summary>Which candy colour this gate is currently painted as.</summary>
        public CandyColorDef Colour => _colour;

        /// <summary>Paints the arch and swaps the emblem. Called when a row is dealt.</summary>
        public void Paint(CandyColorDef colour)
        {
            _colour = colour;
            if (colour == null) return;

            if (arch != null) arch.color = colour.Paint;

            if (emblem != null)
            {
                emblem.sprite = colour.Emblem;
                emblem.enabled = colour.Emblem != null;
            }

            if (opening != null)
            {
                // A darkened version of the paint rather than flat black, so each
                // gate still reads as its own colour from a distance.
                Color inner = colour.Paint * 0.28f;
                inner.a = 0.78f;
                opening.color = inner;
            }
        }
    }
}

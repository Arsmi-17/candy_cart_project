using UnityEngine;

namespace CandyKart.Data
{
    /// <summary>
    /// One candy colour the player has to recognise: the word printed on the sign,
    /// the paint used on the gate, and the emblem sticker that sits on the arch.
    /// Adding a colour to the game means adding one of these and dropping it into
    /// the <see cref="CandyColorPalette"/> - no code changes.
    /// </summary>
    [CreateAssetMenu(menuName = "Candy Kart/Candy Colour", fileName = "Colour_")]
    public sealed class CandyColorDef : ScriptableObject
    {
        [Header("Identity")]
        [Tooltip("Word printed on the road sign. Kept short so it reads at speed.")]
        [SerializeField] private string displayWord = "MINT";

        [Tooltip("Stable id used by save data and analytics. Never shown to players.")]
        [SerializeField] private string id = "mint";

        [Header("Paint")]
        [Tooltip("Colour of the gate arch and of the word when it is printed honestly.")]
        [SerializeField] private Color paint = Color.white;

        [Tooltip("Darker shade used for the word on the cream sign, so it stays legible.")]
        [SerializeField] private Color inkOnSign = Color.black;

        [Header("Sticker")]
        [Tooltip("Emblem sprite shown on the gate keystone (lollipop, mint, lemon...).")]
        [SerializeField] private Sprite emblem;

        public string DisplayWord => displayWord;
        public string Id => id;
        public Color Paint => paint;
        public Color InkOnSign => inkOnSign;
        public Sprite Emblem => emblem;
    }
}

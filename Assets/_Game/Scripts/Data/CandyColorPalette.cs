using System.Collections.Generic;
using UnityEngine;

namespace CandyKart.Data
{
    /// <summary>
    /// The full set of candy colours in play, plus the sampling helpers the gate
    /// spawner needs. Kept as an asset so designers can reorder or trim the set
    /// without touching the spawner.
    /// </summary>
    [CreateAssetMenu(menuName = "Candy Kart/Candy Colour Palette", fileName = "CandyColorPalette")]
    public sealed class CandyColorPalette : ScriptableObject
    {
        [SerializeField] private List<CandyColorDef> colours = new List<CandyColorDef>();

        private readonly List<int> _shuffleBuffer = new List<int>(16);

        public int Count => colours.Count;

        public CandyColorDef this[int index] => colours[index];

        /// <summary>
        /// Fills <paramref name="destination"/> with distinct colour indices, drawn in
        /// random order. Used to paint one row of gates so no colour repeats in a row.
        /// </summary>
        public void PickDistinct(int howMany, System.Random rng, IList<int> destination)
        {
            if (destination == null) return;
            destination.Clear();
            if (colours.Count == 0) return;

            _shuffleBuffer.Clear();
            for (int i = 0; i < colours.Count; i++) _shuffleBuffer.Add(i);

            // Fisher-Yates, but we only need the first `howMany` entries settled.
            int take = Mathf.Min(howMany, _shuffleBuffer.Count);
            for (int i = 0; i < take; i++)
            {
                int j = i + rng.Next(_shuffleBuffer.Count - i);
                (_shuffleBuffer[i], _shuffleBuffer[j]) = (_shuffleBuffer[j], _shuffleBuffer[i]);
                destination.Add(_shuffleBuffer[i]);
            }
        }

        /// <summary>Any colour index other than <paramref name="except"/>.</summary>
        public int PickOtherThan(int except, System.Random rng)
        {
            if (colours.Count <= 1) return except;
            int pick = rng.Next(colours.Count - 1);
            return pick >= except ? pick + 1 : pick;
        }

        public int IndexOf(CandyColorDef def) => colours.IndexOf(def);

#if UNITY_EDITOR
        private void OnValidate()
        {
            if (colours.Count < 4)
            {
                Debug.LogWarning($"{name}: a gate row needs 4 distinct colours, palette has {colours.Count}.", this);
            }
        }
#endif
    }
}

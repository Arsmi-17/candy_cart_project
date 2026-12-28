using System;
using UnityEngine;

namespace CandyKart.Gameplay
{
    /// <summary>
    /// A roadside candy tree, drawn as three stacked sprites rendered from 3D (Tools/world3d):
    /// trunk at the back, the canopy (the only part that takes the zone colour), details on top.
    /// </summary>
    public sealed class SceneryItem : MonoBehaviour
    {
        [Serializable]
        public struct Variant
        {
            [Tooltip("Trunk or stick, with the white sticker rim around the whole tree.")]
            public Sprite trunk;
            [Tooltip("White canopy: tinted per zone.")]
            public Sprite canopy;
            [Tooltip("Sprinkles, cherry, star... never tinted.")]
            public Sprite detail;
        }

        [Tooltip("Canopy renderer: the only one that takes the zone colour.")]
        [SerializeField] private SpriteRenderer head;
        [SerializeField] private SpriteRenderer swirl;
        [SerializeField] private SpriteRenderer stick;
        [Tooltip("Tree kinds; the spawner picks one each time it re-dresses the prop.")]
        [SerializeField] private Variant[] variants = Array.Empty<Variant>();

        public int VariantCount => variants == null ? 0 : variants.Length;

        public void SetVariant(int index)
        {
            if (VariantCount == 0) return;
            Variant v = variants[Mathf.Clamp(index, 0, variants.Length - 1)];
            if (stick != null) stick.sprite = v.trunk;
            if (head != null) head.sprite = v.canopy;
            if (swirl != null) swirl.sprite = v.detail;
        }

        public void Tint(Color colour)
        {
            if (head != null) head.color = colour;
        }

        /// <summary>Flips the tree so a line of them does not look stamped out.</summary>
        public void SetFlipped(bool flipped)
        {
            if (head != null) head.flipX = flipped;
            if (swirl != null) swirl.flipX = flipped;
            if (stick != null) stick.flipX = flipped;
        }
    }
}

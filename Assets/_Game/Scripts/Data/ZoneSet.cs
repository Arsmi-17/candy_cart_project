using System.Collections.Generic;
using UnityEngine;

namespace CandyKart.Data
{
    /// <summary>Ordered list of zones; the run cycles through it forever.</summary>
    [CreateAssetMenu(menuName = "Candy Kart/Zone Set", fileName = "ZoneSet")]
    public sealed class ZoneSet : ScriptableObject
    {
        [SerializeField] private List<ZoneDef> zones = new List<ZoneDef>();

        public int Count => zones.Count;

        /// <summary>Wraps, so zone 7 of a 4-zone set is zone 3 again.</summary>
        public ZoneDef At(int index)
        {
            if (zones.Count == 0) return null;
            return zones[((index % zones.Count) + zones.Count) % zones.Count];
        }
    }
}

using System;
using UnityEngine;
using UnityEngine.UI;
using CandyKart.Core;
using CandyKart.Data;

namespace CandyKart.UI
{
    /// <summary>
    /// The running power-ups, stacked down the left edge of the HUD (SCREENS.md 2,
    /// PowerUpHudIcon): each one's badge with its remaining time shaded off like a clock.
    /// The shield has no clock; it sits there until it is spent. A power-up about to run out
    /// blinks, so its end is never a surprise.
    ///
    /// A view that polls: the timers change every frame anyway, and the GameManager is the one
    /// source of what is running.
    /// </summary>
    public sealed class PowerUpHudView : MonoBehaviour
    {
        [Serializable]
        public struct Slot
        {
            public GameObject root;
            public Image icon;
            [Tooltip("Radial fill over the icon: the share of the time already used.")]
            public Image elapsed;
        }

        [SerializeField] private Slot[] slots = Array.Empty<Slot>();

        [Tooltip("Seconds left at which a timer starts to blink.")]
        [SerializeField] private float blinkFrom = 2f;
        [SerializeField] private float blinkRate = 8f;

        private void OnEnable() => HideAll();

        private void LateUpdate()
        {
            GameManager game = GameManager.Instance;
            if (game == null || game.PowerUpSet == null || !game.State.IsDuringRun())
            {
                HideAll();
                return;
            }

            int used = 0;
            for (int k = 0; k < PowerUpSet.KindCount && used < slots.Length; k++)
            {
                var kind = (PowerUpKind)k;
                if (!game.PowerUps.IsActive(kind)) continue;
                PowerUpSet.PowerUpDef def = game.PowerUpSet.Find(kind);
                if (def == null || def.icon == null) continue;

                Slot slot = slots[used++];
                if (slot.root != null && !slot.root.activeSelf) slot.root.SetActive(true);
                if (slot.icon != null)
                {
                    slot.icon.sprite = def.icon;
                    float left = game.PowerUps.SecondsLeft(kind);
                    bool blink = kind != PowerUpKind.Shield && left < blinkFrom &&
                                 Mathf.Repeat(Time.unscaledTime * blinkRate, 2f) > 1f;
                    Color c = slot.icon.color;
                    c.a = blink ? 0.35f : 1f;
                    slot.icon.color = c;
                }
                if (slot.elapsed != null) slot.elapsed.fillAmount = 1f - game.PowerUps.Fraction(kind);
            }

            for (int i = used; i < slots.Length; i++)
                if (slots[i].root != null && slots[i].root.activeSelf) slots[i].root.SetActive(false);
        }

        private void HideAll()
        {
            foreach (Slot s in slots)
                if (s.root != null) s.root.SetActive(false);
        }
    }
}

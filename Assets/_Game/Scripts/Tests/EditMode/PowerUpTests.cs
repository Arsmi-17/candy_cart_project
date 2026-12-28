using NUnit.Framework;
using UnityEngine;
using CandyKart.Core;
using CandyKart.Data;

namespace CandyKart.Tests
{
    /// <summary>The power-up rules that do not need a scene: clocks, the shield charge, weighted picks.</summary>
    public sealed class PowerUpTests
    {
        [Test]
        public void Timed_power_up_runs_out_and_says_so()
        {
            var state = new PowerUpState();
            PowerUpKind? ended = null;
            state.Activate(PowerUpKind.Taffy, 8f);

            state.Tick(4f, k => ended = k);
            Assert.IsTrue(state.IsActive(PowerUpKind.Taffy));
            Assert.AreEqual(0.5f, state.Fraction(PowerUpKind.Taffy), 1e-4f);
            Assert.IsNull(ended);

            state.Tick(4.5f, k => ended = k);
            Assert.IsFalse(state.IsActive(PowerUpKind.Taffy));
            Assert.AreEqual(PowerUpKind.Taffy, ended);
        }

        [Test]
        public void Picking_up_a_running_one_refills_it()
        {
            var state = new PowerUpState();
            state.Activate(PowerUpKind.Magnet, 10f);
            state.Tick(9f);
            state.Activate(PowerUpKind.Magnet, 10f);
            Assert.AreEqual(1f, state.Fraction(PowerUpKind.Magnet), 1e-4f);
        }

        [Test]
        public void Shield_is_one_charge_with_no_clock()
        {
            var state = new PowerUpState();
            state.Activate(PowerUpKind.Shield, 0f);
            state.Activate(PowerUpKind.Shield, 0f);   // a second pickup does not stack
            state.Tick(100f);
            Assert.IsTrue(state.HasShield);
            Assert.IsTrue(state.TryConsumeShield());
            Assert.IsFalse(state.TryConsumeShield());
            Assert.IsFalse(state.IsActive(PowerUpKind.Shield));
        }

        [Test]
        public void Clear_ends_everything()
        {
            var state = new PowerUpState();
            state.Activate(PowerUpKind.Shield, 0f);
            state.Activate(PowerUpKind.Double, 15f);
            state.Clear();
            for (int k = 0; k < PowerUpSet.KindCount; k++) Assert.IsFalse(state.IsActive((PowerUpKind)k));
        }

        [Test]
        public void Pick_respects_from_gates_and_weights()
        {
            var set = ScriptableObject.CreateInstance<PowerUpSet>();
            try
            {
                set.SetPowerUps(new[]
                {
                    new PowerUpSet.PowerUpDef { kind = PowerUpKind.Taffy, weight = 1f, fromGates = 0 },
                    new PowerUpSet.PowerUpDef { kind = PowerUpKind.Specs, weight = 1f, fromGates = 10 },
                    new PowerUpSet.PowerUpDef { kind = PowerUpKind.Magnet, weight = 0f, fromGates = 0 },
                });
                var rng = new System.Random(5);
                for (int i = 0; i < 200; i++) Assert.AreEqual(PowerUpKind.Taffy, set.Pick(9, rng).kind, "Specs before gate 10");

                int specs = 0;
                for (int i = 0; i < 2000; i++)
                {
                    PowerUpKind kind = set.Pick(10, rng).kind;
                    Assert.AreNotEqual(PowerUpKind.Magnet, kind, "zero weight is never dealt");
                    if (kind == PowerUpKind.Specs) specs++;
                }
                Assert.That(specs, Is.InRange(850, 1150), "equal weights split about evenly");
            }
            finally
            {
                Object.DestroyImmediate(set);
            }
        }
    }
}

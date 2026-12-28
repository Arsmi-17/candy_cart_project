using System;
using CandyKart.Data;

namespace CandyKart.Core
{
    /// <summary>
    /// Which power-ups are running in this run and for how long. Plain C#, so the rules are
    /// testable without a scene: one of each kind at most, picking up a running one refills
    /// it, the shield is a single charge with no clock, and only live play runs the clocks.
    /// </summary>
    public sealed class PowerUpState
    {
        private readonly float[] _left = new float[PowerUpSet.KindCount];
        private readonly float[] _total = new float[PowerUpSet.KindCount];
        private int _shieldCharges;

        public bool HasShield => _shieldCharges > 0;

        public bool IsActive(PowerUpKind kind) =>
            kind == PowerUpKind.Shield ? _shieldCharges > 0 : _left[(int)kind] > 0f;

        /// <summary>1 when just picked up, falling to 0 as it runs out. The shield reads 1 while held.</summary>
        public float Fraction(PowerUpKind kind)
        {
            if (kind == PowerUpKind.Shield) return _shieldCharges > 0 ? 1f : 0f;
            int i = (int)kind;
            return _total[i] <= 0f ? 0f : Math.Max(0f, Math.Min(1f, _left[i] / _total[i]));
        }

        public float SecondsLeft(PowerUpKind kind) => kind == PowerUpKind.Shield ? 0f : Math.Max(0f, _left[(int)kind]);

        /// <summary>Starts a power-up, or refills it to full if it is already running.</summary>
        public void Activate(PowerUpKind kind, float duration)
        {
            if (kind == PowerUpKind.Shield)
            {
                _shieldCharges = 1;
                return;
            }
            int i = (int)kind;
            _total[i] = Math.Max(0.01f, duration);
            _left[i] = _total[i];
        }

        /// <summary>Spends the shield if there is one. True when it saved the run.</summary>
        public bool TryConsumeShield()
        {
            if (_shieldCharges <= 0) return false;
            _shieldCharges--;
            return true;
        }

        /// <summary>Runs the clocks. <paramref name="ended"/> hears each kind that runs out.</summary>
        public void Tick(float deltaTime, Action<PowerUpKind> ended = null)
        {
            if (deltaTime <= 0f) return;
            for (int i = 0; i < _left.Length; i++)
            {
                if (_left[i] <= 0f) continue;
                _left[i] -= deltaTime;
                if (_left[i] <= 0f)
                {
                    _left[i] = 0f;
                    ended?.Invoke((PowerUpKind)i);
                }
            }
        }

        public void Clear()
        {
            Array.Clear(_left, 0, _left.Length);
            Array.Clear(_total, 0, _total.Length);
            _shieldCharges = 0;
        }
    }
}

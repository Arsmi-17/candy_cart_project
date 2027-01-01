using System;
using UnityEngine;
using CandyKart.Core;

namespace CandyKart.Modes
{
    /// <summary>Classic: the game as it always was. The base the other modes adjust.</summary>
    public class ClassicRules : IRunRules
    {
        public virtual ModeKind Kind => ModeKind.Classic;
        public virtual bool ScoresPoints => true;
        public virtual bool AllowsRevive => true;
        public virtual bool AllowsHeadStart => true;
        public virtual bool AllowsPerks => true;
        public float CoinRate { get; }
        public virtual bool IsOver => false;
        public virtual float TimeLeft => float.NaN;
        public virtual TwistOverrides Twists => null;

        public event Action<float> TimeChanged;

        public ClassicRules(float coinRate = 1f) => CoinRate = Mathf.Max(0f, coinRate);

        public virtual WrongGateOutcome OnWrongGate() => WrongGateOutcome.EndRun;
        public virtual void OnGraded(GateGrade grade) { }
        public virtual void Tick(float seconds) { }

        protected void RaiseTimeChanged(float delta) => TimeChanged?.Invoke(delta);
    }

    /// <summary>Zen: a wrong gate is a bump, the run never ends, nothing is scored.</summary>
    public sealed class ZenRules : ClassicRules
    {
        public ZenRules(float coinRate) : base(coinRate) { }
        public override ModeKind Kind => ModeKind.Zen;
        public override bool ScoresPoints => false;
        public override bool AllowsRevive => false;
        public override bool AllowsHeadStart => false;
        public override WrongGateOutcome OnWrongGate() => WrongGateOutcome.Bump;
    }

    /// <summary>Time Attack: a clock; a wrong gate costs time, a Perfect buys some back.</summary>
    public sealed class TimeAttackRules : ClassicRules
    {
        private readonly float _penalty;
        private readonly float _perfectBonus;
        private float _left;

        public TimeAttackRules(float coinRate, float seconds, float penalty, float perfectBonus) : base(coinRate)
        {
            _left = Mathf.Max(0f, seconds);
            _penalty = Mathf.Max(0f, penalty);
            _perfectBonus = Mathf.Max(0f, perfectBonus);
        }

        public override ModeKind Kind => ModeKind.TimeAttack;
        public override bool AllowsRevive => false;
        public override bool IsOver => _left <= 0f;
        public override float TimeLeft => _left;

        public override WrongGateOutcome OnWrongGate()
        {
            float taken = Mathf.Min(_penalty, _left);
            _left -= taken;
            if (taken > 0f) RaiseTimeChanged(-taken);
            return WrongGateOutcome.Bump;
        }

        public override void OnGraded(GateGrade grade)
        {
            if (grade != GateGrade.Perfect || _perfectBonus <= 0f || IsOver) return;
            _left += _perfectBonus;
            RaiseTimeChanged(_perfectBonus);
        }

        public override void Tick(float seconds)
        {
            if (seconds > 0f) _left = Mathf.Max(0f, _left - seconds);
        }
    }

    /// <summary>Daily Challenge: today's road and twist, equal terms, one mistake ends it.</summary>
    public sealed class DailyRules : ClassicRules
    {
        private readonly TwistOverrides _twists;

        public DailyRules(float coinRate, TwistOverrides twists) : base(coinRate) => _twists = twists;

        public override ModeKind Kind => ModeKind.Daily;
        public override bool AllowsRevive => false;
        public override bool AllowsHeadStart => false;
        public override bool AllowsPerks => false;
        public override TwistOverrides Twists => _twists;
    }
}

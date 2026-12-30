using System;
using System.Collections.Generic;

namespace ChainFall.Features.Puzzle.Domain
{
    internal sealed class SurvivalPressure
    {
        private readonly SurvivalPressureSettings _config;
        private MatchRandom _random;
        private readonly PuzzleExperimentRules _rules;
        private int _emissions;
        private int _counterTicks;

        public SurvivalPressure(SurvivalPressureSettings config, int seed, PuzzleExperimentRules rules = null)
        {
            _config = config;
            _rules = rules ?? new PuzzleExperimentRules();
            _random = new MatchRandom(seed, stream: 2);
            NextAttackTick = config.FirstVolleyTick;
        }

        internal SurvivalPressure Copy()
        {
            var copy = (SurvivalPressure)MemberwiseClone();
            copy._random = _random.Copy();
            return copy;
        }

        public long NextAttackTick { get; private set; }

        public AttackSource LastSource { get; private set; }
        public int LastCount { get; private set; }

        public int DelayNextVolley(long tick, int area)
        {
            if (area == 0 || !_config.EnableCounterattackDelay)
                return 0;
            var delay = Math.Min(_config.CounterDelayMaxTicks - _counterTicks, area * _config.CounterTicksPerCell);
            NextAttackTick = Math.Max(tick, NextAttackTick) + delay;
            _counterTicks += delay;
            return delay;
        }

        public bool TryEmit(long tick, List<GarbageSize> sizes)
        {
            if (tick < NextAttackTick)
                return false;

            var stage = tick >= _config.LateStageTick ? 2 : tick >= _config.MiddleStageTick ? 1 : 0;
            NextAttackTick = tick + (stage == 2 ? _config.LateIntervalTicks : stage == 1 ? _config.MiddleIntervalTicks : _config.EarlyIntervalTicks);
            _counterTicks = 0;
            var firstVolley = _emissions++ == 0;
            if (_rules.EnableShockPanels && _rules.EnableMetalGarbage && _config.AutomaticShockPercent > 0 &&
                ((!_rules.EnableComboAttacks && !_rules.EnableChainAttacks) || !firstVolley) &&
                _random.Next(100) < _config.AutomaticShockPercent)
            {
                LastSource = AttackSource.Shock;
                LastCount = _config.AutomaticShockPanelCount;
                AttackRules.AddAttack(LastSource, LastCount, _rules, sizes);
                return true;
            }
            if (!_rules.EnableComboAttacks && !_rules.EnableChainAttacks)
                return false;
            var useChain = !_rules.EnableComboAttacks || (!firstVolley && stage > 0 && _rules.EnableChainAttacks &&
                _random.Next(100) < (stage == 1 ? _config.MiddleChainPercent : _config.LateChainPercent));
            if (useChain)
            {
                LastSource = AttackSource.Chain;
                LastCount = stage < 2 ? _config.MiddleChainDepth :
                    _random.Next(_config.MiddleChainDepth, _config.LateMaximumChainDepth + 1);
            }
            else
            {
                LastSource = AttackSource.Combo;
                var comboMaximum = stage == 2 ? _config.LateComboMaximum :
                    stage == 1 ? _config.MiddleComboMaximum : _config.EarlyComboMaximum;
                LastCount = firstVolley ? _config.FirstVolleyComboPanels :
                    _random.Next(AttackRules.MinimumComboPanels, comboMaximum + 1);
            }
            AttackRules.AddAttack(LastSource, LastCount, _rules, sizes);
            return true;
        }
    }
}

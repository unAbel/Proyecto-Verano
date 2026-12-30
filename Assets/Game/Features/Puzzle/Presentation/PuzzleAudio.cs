using ChainFall.Features.Puzzle.Domain;
using UnityEngine;

namespace ChainFall.Features.Puzzle.Presentation
{
    public sealed class PuzzleAudio : MonoBehaviour
    {
        [SerializeField] private AudioClip _swap;
        [SerializeField] private AudioClip _pop;
        [SerializeField] private AudioClip _combo;
        [SerializeField] private AudioClip _chain;
        [SerializeField] private AudioClip _incoming;
        [SerializeField] private AudioClip _attack;
        [SerializeField] private AudioClip _impact;
        [SerializeField] private AudioClip _convert;
        [SerializeField] private AudioClip _danger;
        [SerializeField] private AudioClip _defeat;
        [SerializeField, Range(1, 6)] private int _voiceCount = 6;
        [SerializeField, Range(0, 1)] private float _volume = .48f;
        [SerializeField, Min(.045f)] private float _popIntervalSeconds = .045f;

        private AudioSource[] _voices;
        private int[] _priorities;
        private long _lastPopTick = long.MinValue / 2;
        private long _lastAttackTick = -1;
        private long _lastIncomingTick = -1;

        public void Initialize()
        {
            if (_voices != null)
                return;
            if (_voiceCount < 1 || _volume is < 0 or > 1 || _popIntervalSeconds <= 0)
                throw new System.InvalidOperationException($"{name}: invalid _voiceCount, _volume or _popIntervalSeconds.");
            var clips = new (string Field, AudioClip Clip)[]
            {
                (nameof(_swap), _swap), (nameof(_pop), _pop), (nameof(_combo), _combo), (nameof(_chain), _chain),
                (nameof(_incoming), _incoming), (nameof(_attack), _attack), (nameof(_impact), _impact),
                (nameof(_convert), _convert), (nameof(_danger), _danger), (nameof(_defeat), _defeat)
            };
            foreach (var clip in clips)
                if (!clip.Clip)
                    Debug.LogWarning($"{name}: optional clip {clip.Field} is unassigned.", this);
            _voices = new AudioSource[_voiceCount];
            _priorities = new int[_voiceCount];
            for (var index = 0; index < _voices.Length; index++)
            {
                var voice = gameObject.AddComponent<AudioSource>();
                voice.playOnAwake = false;
                voice.spatialBlend = 0;
                voice.ignoreListenerPause = true;
                _voices[index] = voice;
            }
        }

        public void Clear()
        {
            if (_voices != null)
                foreach (var voice in _voices)
                    if (voice)
                        voice.Stop();
            _lastPopTick = long.MinValue / 2;
            _lastAttackTick = _lastIncomingTick = -1;
        }

        private void OnDisable() => Clear();

        public void Interact() => Play(_swap, 0, 1.15f);

        public void Finish(bool draw, bool won)
        {
            Clear();
            Play(draw ? _convert : won ? _chain : _defeat, 6, won ? 1.18f : 1);
        }

        public void Receive(PuzzleEvent signal)
        {
            switch (signal.Kind)
            {
                case PuzzleEventKind.Swap:
                    Play(_swap, 0, 1);
                    break;
                case PuzzleEventKind.Pop:
                    if (signal.Tick - _lastPopTick >= Mathf.CeilToInt(_popIntervalSeconds * PuzzleConfig.TicksPerSecond))
                    {
                        _lastPopTick = signal.Tick;
                        Play(_pop, 1, 1 + .035f * (signal.Tick % 5));
                    }
                    break;
                case PuzzleEventKind.Combo: Play(_combo, 2, Mathf.Min(1.16f, 1 + .02f * (signal.PanelCount - 4))); break;
                case PuzzleEventKind.Chain: Play(_chain, 3, Mathf.Min(1.18f, 1 + .025f * (signal.ChainDepth - 2))); break;
                case PuzzleEventKind.IncomingAttack:
                    if (_lastIncomingTick != signal.Tick)
                        Play(_incoming, 4, 1);
                    _lastIncomingTick = signal.Tick;
                    break;
                case PuzzleEventKind.AttackConfirmed:
                    if (_lastAttackTick != signal.Tick)
                        Play(_attack, 4, 1);
                    _lastAttackTick = signal.Tick;
                    break;
                case PuzzleEventKind.GarbageImpact: Play(_impact, 5, 1); break;
                case PuzzleEventKind.GarbageConverted: Play(_convert, 4, 1); break;
                case PuzzleEventKind.Danger: Play(_danger, 4, 1); break;
                case PuzzleEventKind.Defeat:
                    Clear();
                    Play(_defeat, 6, 1);
                    break;
            }
        }

        private void Play(AudioClip clip, int priority, float pitch)
        {
            if (!clip || _voices == null || !isActiveAndEnabled)
                return;
            var index = -1;
            for (var i = 0; i < _voices.Length; i++)
            {
                var candidate = _voices[i];
                if (!candidate)
                    continue;
                if (!candidate.isPlaying)
                {
                    index = i;
                    break;
                }
                if (_priorities[i] < priority && (index < 0 || _priorities[i] < _priorities[index]))
                    index = i;
            }
            if (index < 0)
                return;
            var voice = _voices[index];
            voice.Stop();
            _priorities[index] = priority;
            voice.clip = clip;
            voice.volume = _volume;
            voice.pitch = pitch;
            voice.Play();
        }
    }
}

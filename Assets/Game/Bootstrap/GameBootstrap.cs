using System;
using System.Collections.Generic;
using System.Linq;
using ChainFall.Features.Profile.Application;
using ChainFall.Features.Profile.Persistence;
using ChainFall.Features.Puzzle.Application;
using ChainFall.Features.Puzzle.Authoring;
using ChainFall.Features.Puzzle.Domain;
using ChainFall.Features.Puzzle.Presentation;
using UnityEngine;
using UnityEngine.UI;

namespace ChainFall.Bootstrap
{
    public sealed partial class GameBootstrap : MonoBehaviour
    {
        [SerializeField] private PuzzleConfigAsset _config;
        [SerializeField] private PuzzleTheme _theme;
        [SerializeField] private PuzzleBoardView _board;
        [SerializeField] private PuzzleInputView _input;
        [SerializeField] private PuzzleHudView _hud;
        [SerializeField] private PuzzleEffectsView _effects;
        [SerializeField] private PuzzleAudio _audio;
        [SerializeField] private SafeAreaLayout _layout;
        [SerializeField] private RaiseInputView _raise;
        [SerializeField] private Button _pauseButton;
        [SerializeField] private Button _resumeButton;
        [SerializeField] private Button _pauseRestartButton;
        [SerializeField] private Button _resultRestartButton;

        private readonly List<PuzzleEvent> _events = new(128);
        private PuzzleSessionController _controller;
        private ProfileService _profile;
        private bool _discardNextDelta;
        private bool _isSubscribed;
        private Action _advanceIntents;
        private GameplayLabView _lab;
        private GameplayLabStore _labStore;
        private GameplayLabDraft _savedLab;
        private GameplayLabDraft _activeLab;
        private bool _resumeAfterLab;

        private void Awake()
        {
            var missing = new List<string>();
            CheckReference(_config, nameof(_config), missing);
            CheckReference(_theme, nameof(_theme), missing);
            CheckReference(_board, nameof(_board), missing);
            CheckReference(_input, nameof(_input), missing);
            CheckReference(_hud, nameof(_hud), missing);
            CheckReference(_effects, nameof(_effects), missing);
            CheckReference(_audio, nameof(_audio), missing);
            CheckReference(_layout, nameof(_layout), missing);
            CheckReference(_raise, nameof(_raise), missing);
            CheckReference(_pauseButton, nameof(_pauseButton), missing);
            CheckReference(_resumeButton, nameof(_resumeButton), missing);
            CheckReference(_pauseRestartButton, nameof(_pauseRestartButton), missing);
            CheckReference(_resultRestartButton, nameof(_resultRestartButton), missing);
            if (missing.Count != 0)
            {
                Debug.LogError($"GameBootstrap in {gameObject.scene.name}: missing {string.Join(", ", missing)}.", this);
                enabled = false;
                return;
            }

            try
            {
                _theme.ValidateForPlay();
                _hud.SetWordmark(_theme.DisplayName);
                _controller = CreateNormalDraft().CreateController();
                _profile = new ProfileService(new LocalProfileStore(UnityEngine.Application.persistentDataPath));
                _profile.Flush();
                _layout.FitBackdrop();
                _opponent = _board.CreatePassiveCopy(_layout.transform);
                _board.Initialize();
                _effects.Initialize();
                _audio.Initialize();
                _input.Initialize(_board);
                _advanceIntents = AdvanceIntents;
                _labRoot = MatchMenu.Area((RectTransform)_layout.transform, "Lab", 0, 0, 1, 1);
                InitializeLab();
                _menu = new MatchMenu((RectTransform)_layout.transform, _theme.DisplayName, Home, PauseCompetition, _theme, _audio);
                BindRun();
                RefreshViews(0);
                Home();
            }
            catch (Exception exception) when (exception is ArgumentException or InvalidOperationException)
            {
                Debug.LogError($"GameBootstrap in {gameObject.scene.name}, config {_config.name}: {exception.Message}", this);
                _controller = null;
                enabled = false;
            }
        }

        private void OnEnable()
        {
            if (_controller == null)
                return;
            _pauseButton.onClick.AddListener(Pause);
            _resumeButton.onClick.AddListener(Resume);
            _pauseRestartButton.onClick.AddListener(Restart);
            _resultRestartButton.onClick.AddListener(Restart);
            _isSubscribed = true;
        }

        private void OnDisable()
        {
            if (!_isSubscribed)
                return;
            _isSubscribed = false;
            if (_menu != null) ReleaseCompetition();
            _controller.Pause();
            if (_pauseButton) _pauseButton.onClick.RemoveListener(Pause);
            if (_resumeButton) _resumeButton.onClick.RemoveListener(Resume);
            if (_pauseRestartButton) _pauseRestartButton.onClick.RemoveListener(Restart);
            if (_resultRestartButton) _resultRestartButton.onClick.RemoveListener(Restart);
            if (_input) _input.CancelGesture();
            if (_raise) _raise.Cancel();
            if (_audio) _audio.Clear();
        }

        private void Update()
        {
            var seconds = Time.unscaledDeltaTime;
            if (_layout.RefreshIfNeeded()) _input.CancelGesture();
            if (_online != null || _competition != null)
            {
                UpdateCompetition(seconds);
                return;
            }
            if (_menu.Visible) return;
            _menu.ShowHome(_controller.Board.Status != PuzzleStatus.Playing && _lab?.IsOpen != true);
            if (_discardNextDelta)
                _discardNextDelta = false;
            else
                _controller.AdvanceFrame(seconds, _advanceIntents);

            if (_controller.TryTakeResult(out var result))
            {
                _input.CancelGesture();
                _raise.Cancel();
                if (_activeLab == null)
                    _profile.TryUpdateBestScore(result.RunId, result.Score);
            }

            DispatchEvents();
            RefreshViews(seconds);
        }

        private void AdvanceIntents()
        {
            if (_controller.Board.Status != PuzzleStatus.Playing)
                return;
            _input.Advance();
            _raise.Advance();
        }

        private void OnApplicationPause(bool isBackgrounded)
        {
            if (!isBackgrounded || !_isSubscribed)
                return;

            if (_competition != null || _online != null)
            {
                PauseCompetition();
                _profile.Flush();
                return;
            }
            PauseGameplay();
            _profile.Flush();
        }

        private void OnApplicationFocus(bool hasFocus)
        {
            if (!hasFocus && _isSubscribed && _menu?.Visible != true)
                Pause();
        }

        private void OnApplicationQuit() => _profile?.Flush();

        private void Pause()
        {
            if (_competition != null || _online != null)
            {
                PauseCompetition();
                _profile.Flush();
                return;
            }
            PauseGameplay();
            _profile.Flush();
            RefreshViews(0);
        }

        private void PauseGameplay()
        {
            if (_controller.Board.Status != PuzzleStatus.Playing)
                return;
            _controller.Pause();
            _input.CancelGesture();
            _raise.Cancel();
            _audio.Clear();
        }

        private void Resume()
        {
            _discardNextDelta = true;
            _controller.Resume();
            RefreshViews(0);
        }

        private void Restart()
        {
            _discardNextDelta = true;
            _controller = (_activeLab ?? CreateNormalDraft()).CreateController();
            BindRun();
            RefreshViews(0);
        }

        private void BindRun()
        {
            _input.Bind(_controller.PlayerInput);
            _raise.Bind(_controller.PlayerInput);
            _board.ResetForRun();
            _hud.ResetForRun();
            _lab?.ResetActivity(_activeLab != null);
            _effects.Clear();
            _audio.Clear();
            _events.Clear();
        }

        private void DispatchEvents()
        {
            _controller.DrainEvents(_events);
            foreach (var signal in _events)
            {
                _board.Receive(signal);
                _lab?.Receive(signal);
                _effects.Receive(signal, _theme);
                _hud.Receive(signal);
                if (_controller.Board.Status != PuzzleStatus.Paused)
                    _audio.Receive(signal);
            }
        }

        private void RefreshViews(float frameSeconds)
        {
            var boardState = _controller.Board;
            if (_layout.RefreshIfNeeded())
                _input.CancelGesture();
            var presentationTick = boardState.Tick + _controller.SubTick;
            _board.Render(boardState, presentationTick, _theme);
            _input.PresentSelection(_theme);
            _effects.Render(presentationTick, (float)boardState.RiseFraction, _theme);
            _hud.Render(boardState, _profile.Profile.BestScore, _profile.Message, frameSeconds, _theme);
        }

        private static void CheckReference(UnityEngine.Object reference, string field, List<string> missing)
        {
            if (!reference)
                missing.Add(field);
        }

        private GameplayLabDraft CreateNormalDraft() => _config.CreateDraft(NewSeed());

        private void InitializeLab()
        {
            try
            {
                _labStore = new GameplayLabStore(UnityEngine.Application.persistentDataPath);
                _savedLab = _labStore.Load(out var warning);
                if (warning != null)
                    Debug.LogWarning(warning, this);
                var scenarios = Resources.LoadAll<GameplayScenarioConfigAsset>("GameplayScenarios")
                    .OrderBy(asset => asset.name, StringComparer.Ordinal).ToArray();
                if (scenarios.Length == 0)
                    throw new InvalidOperationException("GameplayLab: no assets under Resources/GameplayScenarios.");
                _lab = new GameplayLabView(_labRoot, _theme, scenarios,
                    CreateNormalDraft, ApplyLab, OpenLab, CloseLab, UseNormal);
            }
            catch (Exception error) when (error is ArgumentException or InvalidOperationException)
            {
                Debug.LogError($"Gameplay Lab in {gameObject.scene.name}: {error.Message}", this);
            }
        }

        private void OpenLab()
        {
            if (_lab.IsOpen)
                return;
            _resumeAfterLab = _controller.Board.Status == PuzzleStatus.Playing;
            PauseGameplay();
            _lab.Show((_savedLab ?? _activeLab)?.Copy() ?? CreateNormalDraft());
        }

        private void CloseLab()
        {
            _lab.Hide();
            if (_resumeAfterLab)
                Resume();
        }

        private string ApplyLab(GameplayLabDraft draft)
        {
            PuzzleSessionController prepared;
            try
            {
                prepared = draft.CreateController();
            }
            catch (Exception error) when (error is ArgumentException or InvalidOperationException)
            {
                return error.Message;
            }
            _activeLab = draft.Copy();
            _savedLab = _activeLab.Copy();
            if (!_labStore.TrySave(_savedLab, out var warning))
                Debug.LogWarning(warning, this);
            ResetToController(prepared);
            return null;
        }

        private void UseNormal()
        {
            var prepared = CreateNormalDraft().CreateController();
            _activeLab = null;
            ResetToController(prepared);
            _labRoot.gameObject.SetActive(false);
        }

        private void ResetToController(PuzzleSessionController next)
        {
            _controller = next;
            _discardNextDelta = true;
            _lab.Hide();
            BindRun();
            RefreshViews(0);
        }

        private static int NewSeed() => Guid.NewGuid().GetHashCode();
    }
}

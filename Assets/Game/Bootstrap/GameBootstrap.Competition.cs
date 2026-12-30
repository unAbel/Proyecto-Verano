using System;
using System.Threading;
using System.Threading.Tasks;
using ChainFall.Features.Puzzle.Application;
using ChainFall.Features.Puzzle.Domain;
using ChainFall.Features.Puzzle.Presentation;
using ChainFall.Multiplayer;
using UnityEngine;
using UnityEngine.UI;

namespace ChainFall.Bootstrap
{
    public sealed partial class GameBootstrap
    {
        private MatchMenu _menu;
        private RectTransform _labRoot;
        private PuzzleBoardView _opponent;
        private MatchAuthority _competition;
        private OnlineMatch _online;
        private Task _leaving = Task.CompletedTask;
        private ParticipantSlot _local;
        private AiDifficulty _difficulty;
        private CancellationTokenSource _aiLifetime;
        private Task<PuzzleCommand> _decision;
        private long _nextDecision;
        private int _aiSeed;
        private AiSearchSettings _aiSettings;
        private double _aiTicks;
        private bool _finished;
        private long _lastStatsTick;
        private string _lastStatus;
        private ClearFeedback? _ownClear;
        private ClearFeedback? _opponentClear;

        private void Home()
        {
            ReleaseCompetition();
            _controller.Pause();
            _lab?.Hide();
            _labRoot.gameObject.SetActive(false);
            _effects.CompetitiveTarget = null;
            _layout.ShowOpponent(null);
            _opponent.gameObject.SetActive(false);
            _menu.Competition(false);
            _hud.ResetForRun();
            _menu.ShowHome(false);
            _menu.Show("Jugar", ("Individual", () => Solo(false)), ("Versus IA", DifficultyMenu),
                ("Online Versus", OnlineMenu), ("Gameplay Lab", () => Solo(true)));
        }

        private void Solo(bool lab)
        {
            _menu.Hide();
            _labRoot.gameObject.SetActive(lab);
            _activeLab = null;
            Restart();
            if (lab && _lab != null) OpenLab();
        }

        private void DifficultyMenu() => _menu.Show("Versus IA",
            ("Easy", () => StartAi(AiDifficulty.Easy)), ("Normal", () => StartAi(AiDifficulty.Normal)),
            ("Insane", () => StartAi(AiDifficulty.Insane)), ("Volver", Home));

        private void OnlineMenu()
        {
            _menu.Show("Online Versus", ("Crear sala privada", () => Connect(RoomAction.Create)),
                ("Unirse con código", () => Connect(RoomAction.Join)), ("Buscar rival", () => Connect(RoomAction.Search)),
                ("Volver", Home));
            _menu.ShowCode();
        }

        private (PuzzleConfig Config, GarbageDeliverySettings Delivery) CompetitionRules()
        {
            var tuning = CreateNormalDraft().Puzzle;
            tuning.Rules.EnableAttackCancellation = true;
            return (tuning.CreateConfig(null), tuning.CreateDelivery());
        }

        private void Connect(RoomAction action)
        {
            if (!_leaving.IsCompleted || _online != null)
            {
                _menu.Title = "Cerrando sala anterior…";
                return;
            }
            var code = _menu.Code;
            if (action == RoomAction.Join && string.IsNullOrWhiteSpace(code))
            {
                _menu.Title = "Introduce el código";
                return;
            }
            var rules = CompetitionRules();
            _finished = false;
            _online = new OnlineMatch(rules.Config, rules.Delivery);
            _menu.Show("Conectando…", ("Cancelar", Home));
            _online.Open(action, code);
        }

        private void StartAi(AiDifficulty difficulty)
        {
            ReleaseCompetition();
            _finished = false;
            var rules = CompetitionRules();
            _difficulty = difficulty;
            var openingSeed = NewSeed();
            _aiSeed = NewSeed();
            try { _aiSettings = _config.AiSettings(difficulty); }
            catch (Exception error) when (error is ArgumentException or InvalidOperationException)
            {
                Debug.LogError(error.Message, this);
                Home();
                return;
            }
            _aiLifetime = new CancellationTokenSource();
            _nextDecision = _aiSettings.ReactionTicks;
            _aiTicks = 0;
            BeginCompetition(MatchAuthority.CreateVersus(rules.Config, openingSeed, openingSeed, rules.Delivery),
                ParticipantSlot.First, null);
        }

        private void BeginCompetition(MatchAuthority match, ParticipantSlot local, Func<PuzzleCommand, bool> submit)
        {
            _competition = match;
            _local = local;
            _finished = false;
            _lastStatsTick = -60;
            _menu.Hide();
            _menu.Competition(true);
            _menu.PauseButton.gameObject.SetActive(_online == null);
            _labRoot.gameObject.SetActive(false);
            _opponent.gameObject.SetActive(true);
            _layout.ShowOpponent(_opponent.Bounds);
            _effects.CompetitiveTarget = _opponent.Bounds;
            _ownClear = _opponentClear = null;
            _opponent.ResetForRun();
            _board.ResetForRun();
            _hud.ResetForRun();
            _effects.Clear();
            _audio.Clear();
            var input = new PuzzlePlayerInput(match, local, submit, _online == null ? null : () => _online.Channel.PresentedBoard);
            _input.Bind(input);
            _raise.Bind(input);
        }

        private void PauseCompetition()
        {
            _input.CancelGesture();
            _raise.Cancel();
            if (_online != null || _finished || _competition == null) return;
            _menu.Show("Pausa", ("Continuar", _menu.Hide), ("Reiniciar", () => StartAi(_difficulty)), ("Menú", Home));
        }

        private void ReleaseCompetition()
        {
            _aiLifetime?.Cancel();
            _aiLifetime?.Dispose();
            _aiLifetime = null;
            _decision = null;
            if (_online != null) _leaving = _online.CloseAsync();
            _online = null;
            _competition = null;
            if (_input) _input.CancelGesture();
            if (_raise) _raise.Cancel();
            if (_audio) _audio.Clear();
            if (_effects) _effects.Clear();
        }

        private static string Activity(IPuzzleReadView board, ClearFeedback? clear)
        {
            if (board.IsInDanger) return "¡Peligro!";
            if (clear.HasValue && board.Tick - clear.Value.Tick < 90)
            {
                var value = clear.Value;
                if (value.ChainDepth > 1) return $"Cadena ×{value.ChainDepth}";
                if (value.PanelCount >= 4) return $"Combo {value.PanelCount}";
            }
            return board.IsNearTop ? "Cerca del techo" : $"Récord ×{board.BestChain}";
        }

        private void UpdateCompetition(float seconds)
        {
            if (_online != null)
            {
                _online.Update();
                if (_online.Interrupted)
                {
                    var reason = _finished && _competition?.VersusResult is VersusOutcome resultBeforeExit
                        ? ResultTitle(resultBeforeExit) : _online.Status;
                    ReleaseCompetition();
                    _menu.Show(reason, ("Menú", Home));
                    return;
                }
                if (!_online.CanPlay)
                {
                    if (!_menu.Visible)
                        _menu.Show(_online.Status, ("Salir", Home));
                    _menu.Title = _online.Status;
                    return;
                }
                var channel = _online.Channel;
                if (_competition != channel.Match || (_menu.Visible && !_finished))
                    BeginCompetition(channel.Match, channel.Local, channel.Submit);
            }
            else if (!_menu.Visible)
            {
                _aiTicks += Math.Min(seconds, .1f) * PuzzleConfig.TicksPerSecond;
                while (_aiTicks >= 1 && !_finished && !_competition.VersusResult.HasValue)
                {
                    _aiTicks--;
                    AdvanceAi();
                    _competition.AdvanceOneTick();
                    _input.Advance();
                    _raise.Advance();
                }
            }
            if (_menu.Visible || _finished) return;
            var rival = _local == ParticipantSlot.First ? ParticipantSlot.Second : ParticipantSlot.First;
            _online?.Channel.AdvancePrediction(seconds);
            var local = _online?.Channel.PresentedBoard ?? _competition.ReadBoard(_local);
            var remote = _competition.ReadBoard(rival);
            if (_online != null)
            {
                _input.Advance();
                _raise.Advance();
            }
            _competition.DrainEvents(_local, _events);
            foreach (var signal in _events)
            {
                if (signal.Kind == PuzzleEventKind.ClearCommitted)
                    _ownClear = new ClearFeedback(signal.Tick, signal.PanelCount, signal.ChainDepth);
                _board.Receive(signal);
                _effects.Receive(signal, _theme);
                _hud.Receive(signal);
                if (signal.Kind != PuzzleEventKind.Defeat) _audio.Receive(signal);
            }
            _competition.DrainEvents(rival, _events);
            foreach (var signal in _events)
            {
                if (signal.Kind == PuzzleEventKind.ClearCommitted)
                    _opponentClear = new ClearFeedback(signal.Tick, signal.PanelCount, signal.ChainDepth);
                _opponent.Receive(signal);
            }
            var time = local.Tick + (_online == null ? _aiTicks : 0);
            _board.Render(local, time, _theme);
            _opponent.Render(remote, _online == null ? time : remote.Tick, _theme);
            _input.PresentSelection(_theme);
            _effects.Render(_online?.Channel.ConfirmedTick ?? time, (float)local.RiseFraction, _theme);
            _hud.RenderCompetition(local, _theme);
            var status = _online?.Status ?? _difficulty.ToString();
            if (local.Tick - _lastStatsTick >= 6 || _lastStatus != status)
            {
                _lastStatsTick = local.Tick;
                _lastStatus = status;
                _menu.SetStats($"<b><color=#61EACB>{status}</color>    {local.Tick / 3600:00}:{local.Tick / 60 % 60:00}</b>\n" +
                    $"Recibes  {local.PendingAttackPower}    Rival  {remote.PendingAttackPower}\n" +
                    $"Tú   {Activity(local, _ownClear)}\nRival   {Activity(remote, _opponentClear)}");
            }
            if (_competition.VersusResult is not VersusOutcome result) return;
            _finished = true;
            _audio.Finish(result == VersusOutcome.Draw,
                result != VersusOutcome.Draw && (result == VersusOutcome.FirstWins) == (_local == ParticipantSlot.First));
            _input.CancelGesture();
            _raise.Cancel();
            if (_online == null)
                _menu.Show(ResultTitle(result), ("Revancha", Rematch), ("Dificultad", ChangeDifficulty), ("Menú", Home));
            else
                _menu.Show(ResultTitle(result), ("Revancha", Rematch), ("Menú", Home));
        }

        private string ResultTitle(VersusOutcome result)
        {
            if (result == VersusOutcome.Draw) return "Empate";
            return (result == VersusOutcome.FirstWins) == (_local == ParticipantSlot.First) ? "Victoria" : "Derrota";
        }

        private void ChangeDifficulty()
        {
            Home();
            DifficultyMenu();
        }

        private void Rematch()
        {
            if (_online == null) StartAi(_difficulty);
            else
            {
                _online.RequestRematch();
                _menu.Show("Esperando rival…", ("Salir", Home));
            }
        }

        private void AdvanceAi()
        {
            var board = _competition.ReadBoard(ParticipantSlot.Second);
            if (_decision != null && _decision.IsCompleted)
            {
                if (_decision.IsFaulted)
                {
                    Debug.LogError($"AI search failed: {_decision.Exception}", this);
                    _menu.Show("Partida interrumpida", ("Menú", Home));
                    _finished = true;
                    return;
                }
                if (!_decision.IsCanceled)
                    _competition.TrySubmit(ParticipantSlot.Second, _decision.Result);
                _decision = null;
            }
            if (_decision != null || board.Tick < _nextDecision) return;
            _nextDecision = board.Tick + _aiSettings.ReactionTicks;
            var observation = new PuzzleAiPlanner(board, _difficulty, _aiSeed, _aiSettings);
            var token = _aiLifetime.Token;
            _decision = Task.Run(() => observation.Decide(token), token);
        }
    }
}

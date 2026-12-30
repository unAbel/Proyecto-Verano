using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using ChainFall.Features.Puzzle.Application;
using ChainFall.Features.Puzzle.Domain;
using UnityEditor;
using UnityEngine;

namespace ChainFall.Features.Puzzle.Authoring
{
    public static class BalanceCampaign
    {
        [Serializable]
        private sealed class Campaign
        {
            public int FirstSeed = 17, Seeds = 1, TickLimit = 10800, Workers = 2;
            public string[] Pairs = { "Normal/Easy", "Insane/Normal" };
            public string Preset = "Assets/Game/Features/Puzzle/Authoring/EndlessPuzzleConfig.asset";
            public string OpponentPreset = "";
            public string Overrides = "";
            public string Revision = "2";
            public int MirrorDelayTicks = 1;
        }

        [Serializable]
        private sealed class Metrics
        {
            public string Difficulty;
            public long Score, LastClear;
            public int Swaps, Combos, Chains, MaxChain, Sent, Received, Converted, Cancelled;
            public int DangerTicks, StopTicks, ShockPops, Pops, Metal, Chained, Normal, Unlocked, Rejected;
            public bool TopOut;

            public void Record(IPuzzleReadView board, List<PuzzleEvent> events)
            {
                if (board.IsInDanger) DangerTicks++;
                if (board.StopFraction > 0) StopTicks++;
                Score = board.Score;
                MaxChain = board.BestChain;
                TopOut = board.Status == PuzzleStatus.GameOver;
                foreach (var signal in events)
                {
                    switch (signal.Kind)
                    {
                        case PuzzleEventKind.Swap: Swaps++; break;
                        case PuzzleEventKind.ClearCommitted:
                            LastClear = signal.Tick;
                            if (signal.PanelCount >= 4) Combos++;
                            break;
                        case PuzzleEventKind.Chain: Chains++; break;
                        case PuzzleEventKind.AttackTransferred: Sent += signal.Size.Area; break;
                        case PuzzleEventKind.IncomingAttack: Received += signal.Size.Area; break;
                        case PuzzleEventKind.AttackCancelled: Cancelled += signal.Power; break;
                        case PuzzleEventKind.GarbageConverted: Converted += signal.Size.Width; break;
                        case PuzzleEventKind.PanelUnlocked: Unlocked++; break;
                        case PuzzleEventKind.Pop:
                            Pops++;
                            if (signal.Panel == PanelKind.Shock) ShockPops++;
                            break;
                        case PuzzleEventKind.GarbageEntered:
                            switch (signal.Size.Kind)
                            {
                                case GarbageKind.Normal: Normal++; break;
                                case GarbageKind.Metal: Metal++; break;
                                case GarbageKind.Chained: Chained++; break;
                            }
                            break;
                    }
                }
            }
        }

        [Serializable]
        private sealed class Result
        {
            public int Seed, Side;
            public string Pair, Outcome;
            public long Ticks, Milliseconds;
            public Metrics A, B;
        }

        [MenuItem("ChainFall/Balance/Run campaign")]
        public static void Run()
        {
            var path = Environment.GetEnvironmentVariable("CHAINFALL_CAMPAIGN");
            if (string.IsNullOrEmpty(path) && !UnityEngine.Application.isBatchMode)
            {
                path = EditorUtility.OpenFilePanel("Campaña", "Docs", "json");
                if (path.Length == 0) return;
            }
            var directory = Environment.GetEnvironmentVariable("CHAINFALL_RESULTS") ??
                Path.Combine("Logs/Balance", Path.GetFileNameWithoutExtension(path ?? "default"));
            RunFromFile(path, directory);
        }

        private static string Profiles(PuzzleConfigAsset preset) =>
            string.Join("\n", Enum.GetValues(typeof(AiDifficulty)).Cast<AiDifficulty>()
                .Select(skill => JsonUtility.ToJson(preset.AiSettings(skill))));

        public static void RunFromFile(string path, string directory)
        {
            var campaign = new Campaign();
            if (!string.IsNullOrEmpty(path)) JsonUtility.FromJsonOverwrite(File.ReadAllText(path), campaign);
            if (campaign.MirrorDelayTicks is < 0 or > 600 || campaign.Seeds < 1 || campaign.Seeds > 10000 || campaign.Workers is < 1 or > 8 ||
                campaign.TickLimit is < 1 or > 216000 || campaign.Pairs == null || campaign.Pairs.Length == 0 ||
                campaign.Pairs.Distinct().Count() != campaign.Pairs.Length)
                throw new ArgumentException("Invalid campaign limits or duplicate pairs.");
            var preset = AssetDatabase.LoadAssetAtPath<PuzzleConfigAsset>(campaign.Preset);
            var opponent = string.IsNullOrEmpty(campaign.OpponentPreset) ? preset :
                AssetDatabase.LoadAssetAtPath<PuzzleConfigAsset>(campaign.OpponentPreset);
            if (!preset || !opponent) throw new ArgumentException("Unknown campaign preset.");
            var draft = preset.CreateDraft(0);
            var competitive = draft.Copy();
            competitive.Puzzle.Rules.EnableAttackCancellation = true;
            if (!string.IsNullOrEmpty(campaign.Overrides))
            {
                var overrides = File.ReadAllText(campaign.Overrides);
                JsonUtility.FromJsonOverwrite(overrides, draft);
                JsonUtility.FromJsonOverwrite(overrides, competitive);
            }
            Directory.CreateDirectory(directory);
            var manifest = string.Join("\n", "Rules " + MatchAuthority.RulesVersion, UnityEngine.Application.unityVersion,
                SystemInfo.operatingSystem, JsonUtility.ToJson(campaign), JsonUtility.ToJson(draft),
                JsonUtility.ToJson(competitive), Profiles(preset), Profiles(opponent));
            var manifestPath = Path.Combine(directory, "campaign.txt");
            if (File.Exists(manifestPath) && File.ReadAllText(manifestPath) != manifest)
                throw new InvalidOperationException("Campaign changed. Select an empty results directory.");
            if (!File.Exists(manifestPath))
            {
                if (Directory.EnumerateFiles(directory, "*.json").Any())
                    throw new InvalidOperationException("Unidentified results. Select an empty results directory.");
                File.WriteAllText(manifestPath + ".tmp", manifest);
                File.Move(manifestPath + ".tmp", manifestPath);
            }
            foreach (var pair in campaign.Pairs)
            {
                var parts = pair.Split('/');
                if (parts.Length != 2) throw new ArgumentException(pair);
                if (!Enum.GetNames(typeof(AiDifficulty)).Contains(parts[0]) ||
                    (parts[1] != "Solo" && !Enum.GetNames(typeof(AiDifficulty)).Contains(parts[1])))
                    throw new ArgumentException(pair);
                var first = Enum.Parse<AiDifficulty>(parts[0]);
                var solo = parts[1] == "Solo";
                var second = solo ? first : Enum.Parse<AiDifficulty>(parts[1]);
                var a = preset.AiSettings(first);
                var b = opponent.AiSettings(second);
                var config = solo ? draft.CreateConfig() : competitive.Puzzle.CreateConfig(null);
                var delivery = draft.Puzzle.CreateDelivery();
                var results = new List<Result>();
                var sides = solo ? 1 : 2;
                var prefix = Path.Combine(directory, first + "-" + (solo ? "Solo" : second.ToString()));
                for (int start = 0; start < campaign.Seeds * sides; start += campaign.Workers)
                {
                    var count = Math.Min(campaign.Workers, campaign.Seeds * sides - start);
                    var batch = new Result[count];
                    string FileName(int index) => prefix + "-" + (start + index) + ".json";
                    for (int i = 0; i < count; i++)
                    {
                        if (!File.Exists(FileName(i))) continue;
                        var saved = JsonUtility.FromJson<Result>(File.ReadAllText(FileName(i)));
                        if (saved == null || saved.Pair != pair || saved.Seed != campaign.FirstSeed + (start + i) / sides ||
                            saved.Side != (start + i) % sides || saved.Ticks <= 0 || saved.Ticks > campaign.TickLimit ||
                            saved.A == null || saved.B == null || string.IsNullOrEmpty(saved.Outcome))
                            throw new InvalidDataException(FileName(i));
                        batch[i] = saved;
                    }
                    var scenarios = new ScenarioSetup[count];
                    if (solo)
                        for (int i = 0; i < count; i++)
                            scenarios[i] = draft.Copy().Scenario;
                    Parallel.For(0, count, i =>
                    {
                        if (batch[i] != null) return;
                        var seed = checked(campaign.FirstSeed + (start + i) / sides);
                        if (solo) scenarios[i].BoardSeed = seed;
                        var match = solo ? MatchAuthority.CreateSurvival(config, scenarios[i], delivery,
                            draft.Pressure.Mode == PressureMode.Scheduled) :
                            MatchAuthority.CreateVersus(config, seed, seed, delivery);
                        var result = new Result { Pair = pair, Seed = seed, Side = (start + i) % sides };
                        Play(match, result, first, a, second, b, solo, campaign.TickLimit, campaign.MirrorDelayTicks);
                        batch[i] = result;
                    });
                    for (int i = 0; i < count; i++)
                    {
                        var file = FileName(i);
                        if (File.Exists(file)) continue;
                        File.WriteAllText(file + ".tmp", JsonUtility.ToJson(batch[i], true));
                        File.Move(file + ".tmp", file);
                    }
                    results.AddRange(batch);
                }
                var ticks = results.Select(x => x.Ticks).OrderBy(x => x).ToArray();
                long Percentile(double p) => ticks[(int)Math.Ceiling(p * ticks.Length) - 1];
                var summary = string.Join(", ", results.GroupBy(x => x.Outcome).Select(g => $"{g.Key} {g.Count()}"));
                summary += $" | ticks mean {ticks.Average():F1} p50 {Percentile(.5)} p90 {Percentile(.9)} p95 {Percentile(.95)}";
                summary += $" | worker ms {results.Sum(x => x.Milliseconds)}";
                File.WriteAllText(prefix + ".txt", summary);
                UnityEngine.Debug.Log($"ChainFall report {pair} {summary}");
            }
        }

        private static void Play(MatchAuthority match, Result result, AiDifficulty first, AiSearchSettings a,
            AiDifficulty second, AiSearchSettings b, bool solo, int limit, int mirrorDelay)
        {
            var timer = Stopwatch.StartNew();
            var events = new List<PuzzleEvent>();
            var slotA = result.Side == 0 ? ParticipantSlot.First : ParticipantSlot.Second;
            var slotB = result.Side == 0 ? ParticipantSlot.Second : ParticipantSlot.First;
            result.A = new Metrics { Difficulty = first.ToString() };
            result.B = new Metrics { Difficulty = solo ? "Solo" : second.ToString() };
            void Decide(ParticipantSlot slot, AiDifficulty skill, AiSearchSettings settings, Metrics metrics, int salt, int delay = 0)
            {
                var board = match.ReadBoard(slot);
                if (board.Tick <= delay || (board.Tick - delay) % settings.ReactionTicks != 0) return;
                var command = new PuzzleAiPlanner(board, skill, unchecked(result.Seed + salt), settings).Decide();
                if (!match.TrySubmit(slot, command)) metrics.Rejected++;
            }
            void Collect(ParticipantSlot slot, Metrics metrics)
            {
                match.DrainEvents(slot, events);
                metrics.Record(match.ReadBoard(slot), events);
            }
            while (result.Ticks < limit && !match.VersusResult.HasValue && !result.A.TopOut)
            {
                Decide(slotA, first, a, result.A, 100);
                if (!solo) Decide(slotB, second, b, result.B, first == second ? 200 : 100, first == second ? mirrorDelay : 0);
                match.AdvanceOneTick();
                result.Ticks++;
                Collect(slotA, result.A);
                if (!solo) Collect(slotB, result.B);
            }
            result.Outcome = match.VersusResult == VersusOutcome.Draw ? "Draw" :
                result.A.TopOut ? (solo ? "TopOut" : "Loss") : result.B.TopOut ? "Win" : "TickLimit";
            result.Milliseconds = timer.ElapsedMilliseconds;
        }
    }
}

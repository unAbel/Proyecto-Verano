using System.Collections.Generic;
using System.IO;
using ChainFall.Features.Puzzle.Application;
using ChainFall.Features.Puzzle.Domain;
using ChainFall.Features.Puzzle.Authoring;
using NUnit.Framework;
using UnityEditor;

namespace ChainFall.Tests.EditMode
{
    public sealed class CompetitionSimulationTests
    {
        [Test]
        public void AuthoredPuzzleAssetsPassValidation() => PuzzleAssetValidation.ValidateAll();

        [Test]
        public void CampaignResumeSkipsPublishedResultsAndRejectsChangedRules()
        {
            var directory = Path.Combine(Path.GetTempPath(), "ChainFall-" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            var config = Path.Combine(directory, "campaign.txt");
            var output = Path.Combine(directory, "results");
            File.WriteAllText(config, "{\"Pairs\":[\"Easy/Solo\"],\"TickLimit\":60}");
            BalanceCampaign.RunFromFile(config, output);
            var result = Path.Combine(output, "Easy-Solo-0.json");
            Assert.IsTrue(File.Exists(result));
            StringAssert.DoesNotContain("instanceID", File.ReadAllText(Path.Combine(output, "campaign.txt")));
            var time = File.GetLastWriteTimeUtc(result);
            using (File.Open(result, FileMode.Open, FileAccess.Read, FileShare.Read))
                BalanceCampaign.RunFromFile(config, output);
            Assert.AreEqual(time, File.GetLastWriteTimeUtc(result));
            File.WriteAllText(config, "{\"TickLimit\":120}");
            Assert.Throws<System.InvalidOperationException>(() => BalanceCampaign.RunFromFile(config, output));
        }

        [TestCase(AiDifficulty.Easy, AiDifficulty.Normal)]
        [TestCase(AiDifficulty.Normal, AiDifficulty.Insane)]
        [TestCase(AiDifficulty.Insane, AiDifficulty.Easy)]
        public void SeededBotsPlayThroughTheAuthority(AiDifficulty first, AiDifficulty second)
        {
            var asset = AssetDatabase.LoadAssetAtPath<PuzzleConfigAsset>(
                "Assets/Game/Features/Puzzle/Authoring/EndlessPuzzleConfig.asset");
            var tuning = asset.CreateDraft(17).Puzzle;
            tuning.Rules.EnableAttackCancellation = true;
            var config = tuning.CreateConfig(null);
            var delivery = tuning.CreateDelivery();
            var profiles = new[] { asset.AiSettings(AiDifficulty.Easy), asset.AiSettings(AiDifficulty.Normal),
                asset.AiSettings(AiDifficulty.Insane) };
            var events = new List<PuzzleEvent>();
            var extended = System.Environment.GetEnvironmentVariable("CHAINFALL_EXTENDED_AI") == "1";
            var lastSeed = extended ? 26 : 18;
            for (var seed = 17; seed <= lastSeed; seed++)
            for (var side = 0; side < (extended ? 2 : 1); side++)
            {
                var leftSkill = side == 0 ? first : second;
                var rightSkill = side == 0 ? second : first;
                var match = MatchAuthority.CreateVersus(config, seed, seed, delivery);
                var left = match.ReadBoard(ParticipantSlot.First);
                var right = match.ReadBoard(ParticipantSlot.Second);
                var protectedTicks = 0;
                var combos = 0;
                var power = 0;
                void Play(ParticipantSlot slot, IPuzzleReadView board, AiDifficulty difficulty)
                {
                    if (board.IsGraceProtected) protectedTicks++;
                    if (board.Tick > 0 && board.Tick % profiles[(int)difficulty].ReactionTicks == 0)
                        match.TrySubmit(slot, new PuzzleAiPlanner(board, difficulty, seed + 100, profiles[(int)difficulty]).Decide());
                    match.DrainEvents(slot, events);
                    foreach (var signal in events)
                    {
                        if (signal.Kind == PuzzleEventKind.ClearCommitted && signal.PanelCount >= 4) combos++;
                        if (signal.Kind == PuzzleEventKind.AttackTransferred) power += signal.Size.Area;
                    }
                }
                while (left.Tick < (extended ? 10800 : 5400) && !match.VersusResult.HasValue)
                {
                    Play(ParticipantSlot.First, left, leftSkill);
                    Play(ParticipantSlot.Second, right, rightSkill);
                    match.AdvanceOneTick();
                }
                Assert.AreEqual(left.Tick, right.Tick);
                Assert.Greater(left.Score + right.Score, 0);
                Assert.IsTrue(MatchAuthority.TryRestoreReplay(match.CaptureReplay(), config, delivery, out var copy));
                CollectionAssert.AreEqual(match.CompetitiveHash(), copy.CompetitiveHash());
                TestContext.WriteLine($"AI seed={seed} {leftSkill}/{rightSkill} ticks={left.Tick} result={match.VersusResult?.ToString() ?? "truncated"} " +
                    $"chains={left.BestChain}/{right.BestChain} combos={combos} garbage={power} protectedTicks={protectedTicks}");
            }
        }
    }
}

using System;
using System.Collections.Generic;
using System.Linq;
using ChainFall.Features.Puzzle.Application;
using ChainFall.Features.Puzzle.Domain;
using ChainFall.Features.Puzzle.Presentation;
using ChainFall.Multiplayer;
using NUnit.Framework;

namespace ChainFall.Tests.EditMode
{
    public sealed class CompetitiveChannelTests
    {
        private readonly PuzzleConfig _config = new(5, 8, 2, .2, .04, 30, .7, 2, .45, .1, .65, .15, .35, 1.5, 10, 20, 50);
        private readonly GarbageDeliverySettings _delivery = new(1.25, 1.5, .4);
        private static PuzzleCommand Move(int column, int row) =>
            PuzzleCommand.Swap(new BoardPosition(column, row), new BoardPosition(column + 1, row));

        [Test]
        public void PredictionClockIgnoresInvalidFramesAndCannotPublishReplay()
        {
            var client = new CompetitiveChannel(_config, _delivery, 11, 1, false, _ => { });
            client.AdvancePrediction(double.NaN);
            client.AdvancePrediction(double.PositiveInfinity);
            client.AdvancePrediction(-2);
            client.AdvancePrediction(.05);
            Assert.AreEqual(3, client.PresentedBoard.Tick);
            Assert.Zero(client.ConfirmedTick);
            var prediction = client.Match.CreatePrediction();
            CollectionAssert.AreEqual(client.Match.CompetitiveHash(), prediction.CompetitiveHash());
            Assert.Throws<InvalidOperationException>(() => prediction.CaptureReplay());
        }

        [Test]
        public void ReorderedBatchesAndRepeatedGenerationsNeverLeakState()
        {
            byte[] previous = null;
            for (var generation = 1; generation <= 32; generation++)
            {
                var batches = new Queue<byte[]>();
                var host = new CompetitiveChannel(_config, _delivery, generation, generation, true, batches.Enqueue);
                var client = new CompetitiveChannel(_config, _delivery, generation, generation, false, _ => { });
                if (previous != null) Assert.IsFalse(client.Receive(previous));
                for (int tick = 0; tick < 12; tick++) host.AdvanceHost();
                var first = batches.Dequeue();
                previous = batches.Dequeue();
                Assert.IsFalse(client.Receive(previous));
                Assert.Zero(client.ConfirmedTick);
                Assert.IsTrue(client.Receive(first));
                Assert.IsTrue(client.Receive(previous));
                Assert.IsFalse(client.Receive(first));
                CollectionAssert.AreEqual(host.Match.CompetitiveHash(), client.Match.CompetitiveHash());
            }
        }

        [Test]
        public void HostRepaysFrameDebtAndIgnoresOnlyNegotiatedSuspension()
        {
            var clock = new HostTickClock(1);
            Assert.Zero(clock.TakeSteps(.99));
            Assert.AreEqual(8, clock.TakeSteps(1.25));
            Assert.AreEqual(7, clock.TakeSteps(1.251));
            clock.Resume(10);
            Assert.AreEqual(6, clock.TakeSteps(10.1));
            Assert.Throws<TimeoutException>(() => clock.TakeSteps(26));
        }

        [Test]
        public void BufferedRaiseExpiresExactlyOnceWhenTheStackReachesTheCeiling()
        {
            var config = new PuzzleConfig(5, 8, 2, 60, 0, 30, 60, 2, .45, .1, .65, .15, .35, 1.5, 10, 20, 50);
            var scenario = new ScenarioSetup
            {
                UseCustomBoard = true,
                BoardRows = Enumerable.Range(0, 11).Select(row => row % 2 == 0 ? "CAMCAM" : "MCAMCA").ToArray()
            };
            var match = MatchAuthority.CreateSurvival(config, scenario, _delivery, false);
            Assert.IsTrue(match.TrySubmit(ParticipantSlot.First, Move(0, 0)));
            Assert.IsTrue(match.TrySubmit(ParticipantSlot.First, PuzzleCommand.Raise(2)));
            for (var tick = 0; tick < 5; tick++) match.AdvanceOneTick();
            var events = new List<PuzzleEvent>();
            match.DrainEvents(ParticipantSlot.First, events);
            Assert.IsTrue(match.ReadBoard(ParticipantSlot.First).IsInDanger);
            Assert.AreEqual(2, events.Single(item => item.Kind == PuzzleEventKind.RaiseBlocked).Tick);
        }

        [Test]
        public void CapturingDuringConversionRetainsCausalAndPressureState()
        {
            var scenario = new ScenarioSetup
            {
                BoardSeed = 24, UseCustomBoard = true, BoardRows = new[] { "CCACMZ" },
                Garbage = new[] { new ScenarioGarbage { Width = 3, Height = 2, Row = 1 } }
            };
            var asset = UnityEditor.AssetDatabase.LoadAssetAtPath<ChainFall.Features.Puzzle.Authoring.PuzzleConfigAsset>(
                "Assets/Game/Features/Puzzle/Authoring/EndlessPuzzleConfig.asset");
            var match = MatchAuthority.CreateSurvival(asset.CreateConfig(), scenario, _delivery, false);
            Assert.IsTrue(match.TrySubmit(ParticipantSlot.First, Move(2, 0)));
            for (var i = 0; i < 6; i++) match.AdvanceOneTick();
            Assert.AreEqual(GarbagePhase.Converting, match.ReadBoard(ParticipantSlot.First).ReadGarbage(0).Phase);
            var copy = match.CaptureState().Restore();
            for (var tick = 0; tick < 900; tick++)
            {
                match.AdvanceOneTick();
                copy.AdvanceOneTick();
                var left = match.ReadBoard(ParticipantSlot.First);
                var right = copy.ReadBoard(ParticipantSlot.First);
                Assert.AreEqual(left.Score, right.Score);
                Assert.AreEqual(left.PendingAttackPower, right.PendingAttackPower);
                Assert.AreEqual(left.GarbageCount, right.GarbageCount);
                Assert.AreEqual(left.BestChain, right.BestChain);
                Assert.AreEqual(left.RiseFraction, right.RiseFraction);
            }
            Assert.AreEqual(2, copy.ReadBoard(ParticipantSlot.First).ConvertedLayers);
        }

        [Test]
        public void InvalidCommitCannotLeakAnEarlierActionOrEvent()
        {
            var commits = new Queue<byte[]>();
            var host = new CompetitiveChannel(_config, _delivery, 17, 1, true, commits.Enqueue);
            var client = new CompetitiveChannel(_config, _delivery, 17, 1, false, _ => { });
            var before = client.Match.CompetitiveHash();
            Assert.IsTrue(host.Submit(Move(0, 0)));
            Assert.IsTrue(host.Submit(Move(2, 0)));
            host.AdvanceHost();
            var packet = commits.Dequeue();
            packet[^1] = packet[^3];
            Assert.IsFalse(client.Receive(packet));
            Assert.Zero(client.ConfirmedTick);
            CollectionAssert.AreEqual(before, client.Match.CompetitiveHash());
            var events = new List<PuzzleEvent>();
            client.Match.DrainEvents(ParticipantSlot.First, events);
            Assert.IsEmpty(events);
        }

        [TestCase(720, 1600)]
        [TestCase(1080, 1920)]
        [TestCase(1179, 2350)]
        [TestCase(1536, 2048)]
        [TestCase(2048, 2732)]
        public void CompetitiveBoardsFitTheSafeViewport(int width, int height)
        {
            var sizes = SafeAreaLayout.CompetitiveSizes(new UnityEngine.Vector2(width, height));
            Assert.That(sizes.x, Is.InRange(1f, width * .92f));
            Assert.That(sizes.y, Is.InRange(1f, width * .36f));
            Assert.Less(.075f + sizes.x * 13 / (6 * height), .72f);
            Assert.Less(.727f + sizes.y * 13 / (6 * height), 1f);
        }

        [Test]
        public void CaptureIsReusableAndRetainsAdmissionCounters()
        {
            var match = MatchAuthority.CreateVersus(_config, 33, 33, _delivery);
            foreach (var column in new[] { 0, 2, 4 })
                Assert.IsTrue(match.TrySubmit(ParticipantSlot.Second, Move(column, 0)));
            var snapshot = match.CaptureState();
            var copy = snapshot.Restore();
            Assert.IsFalse(copy.TrySubmit(ParticipantSlot.Second, Move(0, 1)));
            var before = match.CompetitiveHash();
            for (var i = 0; i < 300; i++) copy.AdvanceOneTick();
            CollectionAssert.AreEqual(before, snapshot.Restore().CompetitiveHash());
            CollectionAssert.AreEqual(before, match.CompetitiveHash());
            for (var i = 0; i < 300; i++) match.AdvanceOneTick();
            CollectionAssert.AreEqual(match.CompetitiveHash(), copy.CompetitiveHash());
        }

        [Test]
        public void ScenarioRestartIgnoresSubsequentEditsToTheDraft()
        {
            var setup = new ScenarioSetup { BoardSeed = 33, UseCustomBoard = true, BoardRows = new[] { "CCACMZ" } };
            var controller = new PuzzleSessionController(_config, setup, _delivery, true);
            setup.BoardRows[0] = "......";
            for (var i = 0; i < 10; i++)
            {
                controller.AdvanceFrame(.1);
                controller.Restart(100 + i);
                Assert.AreEqual(0, controller.Board.Tick);
                Assert.AreEqual(PanelKind.Coral, controller.Board.ReadPanel(0, 0).Kind);
                Assert.AreEqual(PressureMode.Scheduled, controller.Board.ActivePressureMode);
            }
        }

        [Test]
        public void RejectsMalformedStaleAndDuplicateInputAndRecoversFromHashMismatch()
        {
            var requests = new List<byte[]>();
            var commits = new List<byte[]>();
            var host = new CompetitiveChannel(_config, _delivery, 1, 5, true, commits.Add);
            var client = new CompetitiveChannel(_config, _delivery, 1, 5, false, requests.Add);
            Assert.IsTrue(client.Submit(Move(0, 0)));
            var request = requests.Single();
            for (var length = 0; length < request.Length; length++)
                Assert.IsFalse(host.Receive(request.Take(length).ToArray()));
            request[2]--;
            Assert.IsFalse(host.Receive(request));
            request[2]++;
            Assert.IsTrue(host.Receive(request));
            Assert.IsFalse(host.Receive(request));
            for (var i = 0; i < 60; i++) host.AdvanceHost();
            Assert.IsFalse(client.Receive(commits[1]));
            foreach (var packet in commits.Take(commits.Count - 1))
                Assert.IsTrue(client.Receive(packet));
            commits.Last()[^1] ^= 1;
            Assert.IsFalse(client.Receive(commits.Last()));
            Assert.IsTrue(client.NeedsRecovery);
            Assert.IsFalse(client.Recover(new byte[16]));
            Assert.IsTrue(client.Recover(host.Match.CaptureReplay()));
            CollectionAssert.AreEqual(host.Match.CompetitiveHash(), client.Match.CompetitiveHash());
        }

        [Test]
        public void AConnectionGapResetsInputSequenceAndPreservesBothBoards()
        {
            var commits = new Queue<byte[]>();
            var requests = new Queue<byte[]>();
            var host = new CompetitiveChannel(_config, _delivery, 33, 4, true, commits.Enqueue);
            var client = new CompetitiveChannel(_config, _delivery, 33, 4, false, requests.Enqueue);
            Assert.IsTrue(client.Submit(Move(0, 0)));
            Assert.IsTrue(host.Receive(requests.Dequeue()));
            for (var i = 0; i < 125; i++) host.AdvanceHost();
            commits.Clear();
            client.AwaitRecovery();
            Assert.IsFalse(client.Submit(Move(2, 1)));
            Assert.IsFalse(client.Recover(MatchAuthority.CreateVersus(_config, 31, 31, _delivery).CaptureReplay()));
            Assert.IsTrue(client.Recover(host.CaptureRecovery()));
            Assert.IsTrue(client.Submit(Move(2, 1)));
            Assert.IsTrue(host.Receive(requests.Dequeue()));
            host.AdvanceHost();
            Assert.IsTrue(client.Receive(commits.Dequeue()));
            CollectionAssert.AreEqual(host.Match.CompetitiveHash(), client.Match.CompetitiveHash());
        }

        [Test]
        public void ExperimentalVariantsAreReproducibleWithoutChangingLearning()
        {
            var asset = UnityEditor.AssetDatabase.LoadAssetAtPath<ChainFall.Features.Puzzle.Authoring.PuzzleConfigAsset>(
                "Assets/Game/Features/Puzzle/Authoring/EndlessPuzzleConfig.asset");
            var tuning = asset.CreateDraft(3).Puzzle;
            tuning.Rules.EnableClassicGarbagePropagation = true;
            tuning.Rules.ShockPanelPercent = 3;
            tuning.Rules.EnableChainedGarbage = true;
            tuning.Rules.AllowLockedPanelsInMatches = true;
            var config = tuning.CreateConfig(null);
            var shocks = 0;
            for (var seed = 0; seed < 100; seed++)
            {
                var match = MatchAuthority.CreateVersus(config, seed, seed, _delivery);
                var board = match.ReadBoard(ParticipantSlot.First);
                var ids = new HashSet<int>();
                for (var row = 0; row < config.InitialRows; row++)
                for (var column = 0; column < PuzzleConfig.ColumnCount; column++)
                {
                    var panel = board.ReadPanel(column, row);
                    Assert.IsTrue(ids.Add(panel.Id));
                    if (panel.Kind == PanelKind.Shock) shocks++;
                }
                match.AdvanceOneTick();
                CollectionAssert.AreEqual(match.CompetitiveHash(), match.CaptureState().Restore().CompetitiveHash());
            }
            Assert.Greater(shocks, 0);
            Assert.Zero(asset.CreateDraft(3).Puzzle.Rules.ShockPanelPercent);
            TestContext.WriteLine($"Experimental openings=100 shock={shocks}");
        }

        [Test]
        public void ClientAndHostAgreeAtTopOutAndRejectPacketsFromPreviousGeneration()
        {
            var requests = new Queue<byte[]>();
            var commits = new Queue<byte[]>();
            var host = new CompetitiveChannel(_config, _delivery, 11, 12, true, commits.Enqueue);
            var client = new CompetitiveChannel(_config, _delivery, 11, 12, false, requests.Enqueue);
            Assert.IsTrue(client.Submit(Move(0, 0)));
            Assert.IsFalse(host.Receive(requests.Dequeue(), admitInput: false));
            Assert.IsTrue(client.Submit(Move(2, 1)));
            Assert.IsTrue(host.Receive(requests.Dequeue()));
            byte[] last = null;
            while (host.ConfirmedTick < 12000 && !host.Match.VersusResult.HasValue)
            {
                if (host.ConfirmedTick % 30 == 0)
                    host.Submit(PuzzleCommand.Raise());
                host.AdvanceHost();
                while (commits.Count != 0)
                {
                    last = commits.Dequeue();
                    Assert.IsTrue(client.Receive(last));
                }
            }
            Assert.IsTrue(host.Match.VersusResult.HasValue);
            Assert.AreEqual(host.Match.VersusResult, client.Match.VersusResult);
            Assert.AreEqual(host.ConfirmedTick, client.ConfirmedTick);
            Assert.IsFalse(client.Submit(Move(0, 0)));
            CollectionAssert.AreEqual(host.Match.CompetitiveHash(), client.Match.CompetitiveHash());
            var rematch = new CompetitiveChannel(_config, _delivery, 12, 13, false, requests.Enqueue);
            Assert.IsFalse(rematch.Receive(last));
            Assert.Zero(rematch.ConfirmedTick);
        }

        [Test]
        public void AllCompactCommandsRoundTripAndReservedValuesAreRejected()
        {
            for (var value = 0; value < 256; value++)
            {
                var valid = PuzzleCommand.TryDecode((byte)value, out var command);
                Assert.AreEqual(value <= 120 + PuzzleCommand.MaxRaiseBufferTicks, valid);
                if (valid) Assert.AreEqual(value, command.Encode());
            }
        }

        [TestCase(1, 0, 0)]
        [TestCase(5, 3, 5)]
        [TestCase(9, 5, 10)]
        public void ReliableDeliveryAfterJitterLossAndDuplicatesConverges(int delay, int jitter, int loss)
        {
            var random = new Random(123);
            var clock = 0;
            var bytes = 0;
            var retries = 0;
            var queue = new Queue<(int Due, byte[] Data, bool Host)>();
            void Send(byte[] packet, bool hostBound)
            {
                var due = clock + delay + random.Next(jitter + 1);
                bytes += packet.Length;
                if (random.Next(100) < loss)
                {
                    retries++;
                    bytes += packet.Length;
                    due += 2 * delay;
                }
                queue.Enqueue((due, packet, hostBound));
            }
            var host = new CompetitiveChannel(_config, _delivery, 17, 3, true, p => Send(p, false));
            var client = new CompetitiveChannel(_config, _delivery, 17, 3, false, p => Send(p, true));
            var original = client.PresentedBoard.ReadPanel(0, 0).Id;
            Assert.IsTrue(client.Submit(Move(0, 0)));
            Assert.AreEqual(original, client.PresentedBoard.ReadPanel(1, 0).Id);
            Assert.AreEqual(original, host.Match.ReadBoard(ParticipantSlot.Second).ReadPanel(0, 0).Id);
            for (; clock < 700; clock++)
            {
                if (clock is > 0 and < 500 && clock % 40 == 0)
                {
                    client.Submit(Move(2, 1));
                    host.Submit(Move(4, 2));
                }
                while (queue.Count != 0 && queue.Peek().Due <= clock)
                {
                    var item = queue.Dequeue();
                    var target = item.Host ? host : client;
                    target.Receive(item.Data);
                    Assert.IsFalse(target.Receive(item.Data));
                }
                if (clock < 600) host.AdvanceHost();
                client.AdvancePrediction(1d / 60);
            }
            Assert.AreEqual(600, client.ConfirmedTick);
            CollectionAssert.AreEqual(host.Match.CompetitiveHash(), client.Match.CompetitiveHash());
            TestContext.WriteLine($"Codec delay={delay} jitter={jitter} loss={loss}% bytes10s={bytes} retries={retries}");
        }
    }
}

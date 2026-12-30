using System;
using System.IO;
using NUnit.Framework;
using ChainFall.Features.Profile.Application;
using ChainFall.Features.Profile.Persistence;

namespace ChainFall.Tests.EditMode
{
    public sealed class LocalProfileStoreTests
    {
        private string _directory;
        private string _file;
        private LocalProfileStore _store;

        [SetUp]
        public void CreateIsolatedDirectory()
        {
            _directory = Path.Combine(Path.GetTempPath(), "ChainFall.Tests." + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_directory);
            _file = Path.Combine(_directory, "profile.json");
            _store = new LocalProfileStore(_directory);
        }

        [TearDown]
        public void DeleteIsolatedDirectory() => Directory.Delete(_directory, recursive: true);

        [Test]
        public void NewProfileKeepsItsIdentifierAcrossRestarts()
        {
            Assert.That(_store.Load().Status, Is.EqualTo(ProfileLoadStatus.New));
            var first = new ProfileService(_store);
            first.Flush();
            var second = new ProfileService(_store);

            Assert.That(second.Profile.SaveId, Is.EqualTo(first.Profile.SaveId));
            Assert.That(second.Profile.BestScore, Is.Zero);
        }

        [Test]
        public void BestScoreIsMonotonicAndARepeatedRunDoesNotWrite()
        {
            var profile = new ProfileService(_store);
            profile.Flush();
            var runId = Guid.NewGuid();
            Assert.That(profile.TryUpdateBestScore(runId, 120), Is.True);
            var saved = File.ReadAllText(_file);

            Assert.That(profile.TryUpdateBestScore(runId, 500), Is.False);
            Assert.That(profile.TryUpdateBestScore(Guid.NewGuid(), 20), Is.False);
            Assert.That(File.ReadAllText(_file), Is.EqualTo(saved));
            Assert.That(new ProfileService(_store).Profile.BestScore, Is.EqualTo(120));
        }

        [Test]
        public void CorruptPrimaryRecoversAndRetainsValidBackup()
        {
            var id = Guid.NewGuid();
            Save(new ProfileState(id, 60));
            Save(new ProfileState(id, 120));
            var backup = File.ReadAllText(_file + ".bak");
            File.WriteAllText(_file, "corrupt");

            var load = _store.Load();
            Assert.That(load.Status, Is.EqualTo(ProfileLoadStatus.Recovered));
            Assert.That(load.Profile.Value.BestScore, Is.EqualTo(60));
            new ProfileService(_store).Flush();
            Assert.That(_store.Load().Status, Is.EqualTo(ProfileLoadStatus.Loaded));
            Assert.That(_store.Load().Profile.Value.SaveId, Is.EqualTo(id));
            Assert.That(File.ReadAllText(_file + ".bak"), Is.EqualTo(backup));
        }

        [Test]
        public void InterruptedInitialWriteRetainsItsIdentifier()
        {
            var profile = new ProfileState(Guid.NewGuid(), 30);
            Save(profile);
            File.Move(_file, _file + ".tmp");
            Assert.That(_store.Load().Status, Is.EqualTo(ProfileLoadStatus.Recovered));

            new ProfileService(_store).Flush();

            Assert.That(_store.Load().Profile.Value.SaveId, Is.EqualTo(profile.SaveId));
            Assert.That(_store.Load().Profile.Value.BestScore, Is.EqualTo(30));
            Assert.That(File.Exists(_file + ".tmp"), Is.False);
        }

        [TestCase("{\"schemaVersion\":2,\"unrecognized\":true}")]
        [TestCase("damaged")]
        [TestCase("{\"schemaVersion\":1,\"saveId\":\"feb39a54-dd78-4485-9ecb-f3ac2923711d\"}")]
        public void UnrecoverableAndFutureFilesArePreserved(string payload)
        {
            File.WriteAllText(_file, payload);
            var service = new ProfileService(_store);
            Assert.That(service.Message, Is.Not.Null);
            Assert.That(service.TryUpdateBestScore(Guid.NewGuid(), 90), Is.True);
            service.Flush();

            Assert.That(service.Profile.BestScore, Is.EqualTo(90));
            Assert.That(File.ReadAllText(_file), Is.EqualTo(payload));
            Assert.That(_store.Load().Status, Is.EqualTo(ProfileLoadStatus.Unavailable));
        }

        [Test]
        public void FuturePrimaryIsPreservedEvenWithValidBackup()
        {
            var id = Guid.NewGuid();
            Save(new ProfileState(id, 20));
            Save(new ProfileState(id, 30));
            const string futurePayload = "{\"schemaVersion\":5}";
            File.WriteAllText(_file, futurePayload);

            Assert.That(_store.TrySave(new ProfileState(id, 40), out _), Is.False);
            Assert.That(File.ReadAllText(_file), Is.EqualTo(futurePayload));
            Assert.That(File.Exists(_file + ".bak"), Is.True);
        }

        [Test]
        public void AWriteFailureKeepsTheRecordInMemoryAndCanRetry()
        {
            var service = new ProfileService(_store);
            service.Flush();
            Directory.CreateDirectory(_file + ".tmp");
            service.TryUpdateBestScore(Guid.NewGuid(), 240);

            Assert.That(service.Profile.BestScore, Is.EqualTo(240));
            Assert.That(service.Message, Is.Not.Null);
            Directory.Delete(_file + ".tmp");
            Assert.That(_store.Load().Profile.Value.BestScore, Is.Zero);

            service.Flush();
            Assert.That(_store.Load().Profile.Value.BestScore, Is.EqualTo(240));
            Assert.That(service.Message, Is.Null);
        }

        [Test]
        public void AResidualTemporaryFileCannotReplaceACommittedProfile()
        {
            var id = Guid.NewGuid();
            Save(new ProfileState(id, 40));
            File.WriteAllText(_file + ".tmp", "{incomplete");

            var service = new ProfileService(_store);
            Assert.That(service.Profile.SaveId, Is.EqualTo(id));
            Assert.That(service.Profile.BestScore, Is.EqualTo(40));
            Assert.That(service.TryUpdateBestScore(Guid.NewGuid(), 60), Is.True);
            Assert.That(_store.Load().Profile.Value.BestScore, Is.EqualTo(60));
            Assert.That(File.Exists(_file + ".tmp"), Is.False);
        }

        private void Save(ProfileState profile)
        {
            var saved = _store.TrySave(profile, out var error);
            Assert.That(saved, Is.True, error);
        }
    }
}

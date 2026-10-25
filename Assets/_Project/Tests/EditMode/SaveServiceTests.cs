using System.IO;
using LastTrain.Save;
using NUnit.Framework;

namespace LastTrain.Tests
{
    public sealed class SaveServiceTests
    {
        string _directory;
        string _path;

        [SetUp]
        public void SetUp()
        {
            _directory = Path.Combine(Path.GetTempPath(), "LastTrainSaveTests_" + System.Guid.NewGuid().ToString("N"));
            _path = Path.Combine(_directory, "save.json");
        }

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(_directory))
                Directory.Delete(_directory, true);
        }

        [Test]
        public void SavedValues_SurviveReload()
        {
            var first = new SaveService(_path);
            first.Load();
            first.Data.launchCount = 7;
            first.Data.settings.sfxVolume = 0.3f;
            first.Save();

            var second = new SaveService(_path);
            second.Load();
            Assert.AreEqual(7, second.Data.launchCount);
            Assert.AreEqual(0.3f, second.Data.settings.sfxVolume, 1e-4f);
        }

        [Test]
        public void CorruptedFile_FallsBackToBackup()
        {
            var service = new SaveService(_path);
            service.Load();
            service.Data.launchCount = 1;
            service.Save();
            service.Data.launchCount = 2;
            service.Save();

            File.WriteAllText(_path, "{ not json");

            var reloaded = new SaveService(_path);
            reloaded.Load();
            Assert.AreEqual(1, reloaded.Data.launchCount);
        }

        [Test]
        public void Record_VictoryBeatsDefeat_ThenPassengers_ThenHull_ThenTime()
        {
            var service = new SaveService(_path);
            service.Load();

            Assert.IsTrue(service.SubmitRun(new BestRunRecord { victory = false, stationReached = 9, passengersSaved = 40 }));
            Assert.IsTrue(service.SubmitRun(new BestRunRecord { victory = true, passengersSaved = 10, hullRemaining = 5f, runTimeSeconds = 900f }));
            Assert.IsFalse(service.SubmitRun(new BestRunRecord { victory = false, stationReached = 12, passengersSaved = 60 }));
            Assert.IsTrue(service.SubmitRun(new BestRunRecord { victory = true, passengersSaved = 10, hullRemaining = 20f, runTimeSeconds = 900f }));
            Assert.IsTrue(service.SubmitRun(new BestRunRecord { victory = true, passengersSaved = 10, hullRemaining = 20f, runTimeSeconds = 800f }));
            Assert.IsFalse(service.SubmitRun(new BestRunRecord { victory = true, passengersSaved = 9, hullRemaining = 100f, runTimeSeconds = 100f }));

            Assert.AreEqual(800f, service.Data.bestRun.runTimeSeconds);
        }
    }
}

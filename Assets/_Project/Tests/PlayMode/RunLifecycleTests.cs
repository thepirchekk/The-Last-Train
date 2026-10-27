using System;
using System.Collections;
using LastTrain.Combat;
using LastTrain.Cockpit;
using LastTrain.Core;
using LastTrain.Monsters;
using LastTrain.Motion;
using LastTrain.Score;
using LastTrain.Train;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace LastTrain.Tests
{
    /// <summary>
    /// Фаза 19: полный жизненный цикл на настоящих сценах — меню, поездка, возврат, новая поездка, поражение.
    /// Рекорд в настоящее сохранение не пишется (ScoreManager.SubmitRecord = false).
    /// </summary>
    public sealed class RunLifecycleTests
    {
        const float LoadTimeout = 40f;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            Time.timeScale = 1f;
            var game = GameManager.Instance;
            Assume.That(game, Is.Not.Null);
            if (game.State == GameState.Boot)
                game.GoToMainMenu();
            yield return WaitFor(() => !game.IsLoadingScene && game.State == GameState.MainMenu, "главное меню");
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            // Пустая сцена, чтобы поезд и монстры Metro не попали в следующие тесты.
            var empty = SceneManager.CreateScene("Lifecycle Cleanup " + Guid.NewGuid().ToString("N"));
            SceneManager.SetActiveScene(empty);
            for (var i = SceneManager.sceneCount - 1; i >= 0; i--)
            {
                var scene = SceneManager.GetSceneAt(i);
                if (scene != empty && scene.isLoaded && (scene.name == SceneNames.Metro || scene.name == SceneNames.MainMenu))
                    yield return SceneManager.UnloadSceneAsync(scene);
            }
            Time.timeScale = 1f;
        }

        static IEnumerator WaitFor(Func<bool> condition, string what)
        {
            var end = Time.realtimeSinceStartup + LoadTimeout;
            while (!condition())
            {
                if (Time.realtimeSinceStartup > end)
                    Assert.Fail($"Не дождались: {what}");
                yield return null;
            }
        }

        static IEnumerator StartRun()
        {
            var game = GameManager.Instance;
            game.StartNewRun();
            yield return WaitFor(() => !game.IsLoadingScene && game.State == GameState.DepotStartup && UnityEngine.Object.FindAnyObjectByType<ScoreManager>() != null, "загрузка Metro");
            UnityEngine.Object.FindAnyObjectByType<ScoreManager>().SubmitRecord = false;
            yield return null;
        }

        [UnityTest]
        public IEnumerator NewRun_AfterReturnToMenu_StartsClean()
        {
            yield return StartRun();

            // Пачкаем поездку: едем, выпускаем Ползуна, бьём поезд.
            var train = UnityEngine.Object.FindAnyObjectByType<TrainController>();
            UnityEngine.Object.FindAnyObjectByType<TractionInterlock>().SetLock("startup", false);
            UnityEngine.Object.FindAnyObjectByType<ThrottleLeverController>().SetDebugNotch(3);
            yield return new WaitForSeconds(1.5f);
            UnityEngine.Object.FindAnyObjectByType<CrawlerSpawner>().SpawnAt(train.Distance + 6f, 2.4f, 0f);
            var hull = UnityEngine.Object.FindAnyObjectByType<TrainHull>();
            hull.Health.TakeDamage(new DamageInfo(30f, DamageType.Generic));
            yield return null;
            Assert.That(MonsterController.Active.Count, Is.GreaterThan(0));

            GameManager.Instance.ReturnToMenu();
            yield return WaitFor(() => !GameManager.Instance.IsLoadingScene && GameManager.Instance.State == GameState.MainMenu, "возврат в меню");
            Assert.That(MonsterController.Active.Count, Is.Zero, "монстры не переживают выход в меню");

            yield return StartRun();
            train = UnityEngine.Object.FindAnyObjectByType<TrainController>();
            hull = UnityEngine.Object.FindAnyObjectByType<TrainHull>();
            var score = UnityEngine.Object.FindAnyObjectByType<ScoreManager>();
            var adapter = UnityEngine.Object.FindAnyObjectByType<MotionPlatformAdapter>();

            Assert.That(MonsterController.Active.Count, Is.Zero);
            Assert.That(hull.Health.Fraction, Is.EqualTo(1f), "прочность новой поездки полная");
            Assert.That(train.Distance, Is.LessThan(10f), "поезд снова в депо");
            Assert.That(train.Speed, Is.Zero);
            Assert.That(score.Finished, Is.False);
            Assert.That(score.Stats.shocksUsed + score.Stats.crawlersKilled, Is.Zero);
            Assert.That(Time.timeScale, Is.EqualTo(1f));
            Assert.That(adapter.Platform, Is.Not.Null, "платформа доступна и после повторной загрузки");
            Assert.That(adapter.Platform.IsConnected, Is.True);
        }

        [UnityTest]
        public IEnumerator Defeat_ShowsResults_NeutralizesPlatform_AndReturnsToMenu()
        {
            yield return StartRun();
            var game = GameManager.Instance;
            Assert.That(game.TrySetState(GameState.Driving), Is.True);
            UnityEngine.Object.FindAnyObjectByType<TrainHull>().Health.Kill(new DamageInfo(1000f, DamageType.BruteRam));

            var screen = UnityEngine.Object.FindAnyObjectByType<ResultsScreen>();
            yield return WaitFor(() => screen.IsShown, "экран результатов");
            Assert.That(game.State, Is.EqualTo(GameState.Results));
            Assert.That(UnityEngine.Object.FindAnyObjectByType<SegmentManager>().Halted, Is.True, "перегон остановлен, респавна нет");
            Assert.That(UnityEngine.Object.FindAnyObjectByType<MotionPlatformAdapter>().NeutralRequested, Is.True, "FutuRift в нейтрали");

            game.ReturnToMenu();
            yield return WaitFor(() => !game.IsLoadingScene && game.State == GameState.MainMenu, "возврат в меню после поражения");
        }
    }
}

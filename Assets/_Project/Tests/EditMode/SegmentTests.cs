using System.Linq;
using LastTrain.Config;
using LastTrain.Monsters;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace LastTrain.Tests
{
    public sealed class SegmentTests
    {
        static SegmentConfig Leg(int index) =>
            AssetDatabase.LoadAssetAtPath<SegmentConfig>($"Assets/_Project/Configs/Segments/Segment_{index:00}.asset");

        [Test]
        public void Composition_MatchesGdd()
        {
            // GDD, раздел 13; RoadMap, Фаза 10: перегон 1 без монстров, тихие 3, 6, 10.
            Assert.AreEqual(0, Leg(1).TotalMonsters, "Перегон 1 (депо → Бульвар Рокоссовского) без монстров");
            foreach (var quiet in new[] { 1, 3, 6, 10 })
                Assert.IsTrue(Leg(quiet).isQuiet, $"Перегон {quiet} тихий");

            int[][] stages = { new[] { 1, 2, 3, 4 }, new[] { 5, 6, 7 }, new[] { 8, 9, 10 }, new[] { 11, 12, 13 } };
            for (var stage = 0; stage < stages.Length; stage++)
            {
                foreach (var index in stages[stage])
                    Assert.AreEqual(stage + 1, Leg(index).stage, $"Перегон {index} на этапе {stage + 1}");
            }

            // Этап 1 — только Ползуны, этап 2 — первое появление Громилы, финал — 6 Ползунов и 2 Громилы.
            foreach (var index in new[] { 2, 4 })
            {
                Assert.AreEqual(0, Leg(index).bruteCount);
                Assert.LessOrEqual(Leg(index).crawlerCount, 3);
                Assert.LessOrEqual(Leg(index).maxActive, 2);
            }
            Assert.AreEqual(1, Leg(5).bruteCount, "Первое появление Громилы на перегоне 5");
            foreach (var index in new[] { 11, 12, 13 })
            {
                Assert.AreEqual(6, Leg(index).crawlerCount);
                Assert.AreEqual(2, Leg(index).bruteCount);
            }
            for (var index = 1; index <= 13; index++)
                Assert.LessOrEqual(Leg(index).maxActive, 4, "Не больше 4 активных монстров (GDD 21)");
        }

        [Test]
        public void Difficulty_GrowsAlongTheLine()
        {
            var aggression = Enumerable.Range(1, 13).Select(i => Leg(i).aggressionMultiplier).ToArray();
            for (var i = 1; i < aggression.Length; i++)
                Assert.GreaterOrEqual(aggression[i], aggression[i - 1], $"Агрессивность не падает к перегону {i + 1}");
            Assert.Greater(Leg(13).aggressionMultiplier, Leg(12).aggressionMultiplier, "Перегон 13 самый тяжёлый");
        }

        [Test]
        public void Plan_ContainsConfiguredMonsters_SpreadOverLeg()
        {
            var config = ScriptableObject.CreateInstance<SegmentConfig>();
            config.crawlerCount = 5;
            config.bruteCount = 2;
            var plan = SegmentPlan.Build(config, 100f, 800f, new System.Random(3));

            Assert.AreEqual(7, plan.Count);
            Assert.AreEqual(5, plan.Count(e => e.Kind == MonsterKind.Crawler));
            Assert.AreEqual(2, plan.Count(e => e.Kind == MonsterKind.Brute));
            for (var i = 0; i < plan.Count; i++)
            {
                Assert.That(plan[i].TriggerDistance, Is.InRange(100f, 800f));
                if (i > 0)
                    Assert.Greater(plan[i].TriggerDistance, plan[i - 1].TriggerDistance);
            }
            Object.DestroyImmediate(config);
        }

        [Test]
        public void Plan_NeverPutsBrutesBackToBack()
        {
            var config = ScriptableObject.CreateInstance<SegmentConfig>();
            foreach (var (crawlers, brutes) in new[] { (6, 2), (4, 1), (5, 1), (2, 2), (3, 3) })
            {
                config.crawlerCount = crawlers;
                config.bruteCount = brutes;
                for (var seed = 0; seed < 50; seed++)
                {
                    var plan = SegmentPlan.Build(config, 0f, 700f, new System.Random(seed));
                    Assert.AreEqual(brutes, plan.Count(e => e.Kind == MonsterKind.Brute), $"{crawlers}+{brutes}, seed {seed}");
                    for (var i = 1; i < plan.Count; i++)
                        Assert.IsFalse(plan[i].Kind == MonsterKind.Brute && plan[i - 1].Kind == MonsterKind.Brute, $"Громилы подряд: {crawlers}+{brutes}, seed {seed}");
                }
            }
            Object.DestroyImmediate(config);
        }

        [Test]
        public void Plan_IsEmptyForQuietLeg_AndSafeForShortLeg()
        {
            var config = ScriptableObject.CreateInstance<SegmentConfig>();
            config.crawlerCount = 3;
            config.isQuiet = true;
            Assert.IsEmpty(SegmentPlan.Build(config, 0f, 500f, new System.Random(1)));

            config.isQuiet = false;
            var shortLeg = SegmentPlan.Build(config, 300f, 200f, new System.Random(1));
            Assert.AreEqual(3, shortLeg.Count);
            Assert.IsTrue(shortLeg.All(e => Mathf.Approximately(e.TriggerDistance, 300f)), "Короткий перегон: все сразу после отправления");
            Object.DestroyImmediate(config);
        }
    }
}

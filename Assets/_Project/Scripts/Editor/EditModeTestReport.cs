using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.TestTools.TestRunner.Api;
using UnityEngine;

namespace LastTrain.EditorTools
{
    /// <summary>
    /// Запуск EditMode-тестов с отчётом в Library/EditModeTestReport.txt: CLI Unity видит только PlayMode-тесты.
    /// </summary>
    public static class EditModeTestReport
    {
        const string ReportPath = "Library/EditModeTestReport.txt";

        [MenuItem("Last Train/Debug/Run EditMode Tests")]
        public static void Run()
        {
            File.WriteAllText(ReportPath, "running");
            var api = ScriptableObject.CreateInstance<TestRunnerApi>();
            api.RegisterCallbacks(new Callbacks());
            api.Execute(new ExecutionSettings(new Filter { testMode = TestMode.EditMode }));
        }

        sealed class Callbacks : ICallbacks
        {
            public void RunStarted(ITestAdaptor testsToRun) { }

            public void RunFinished(ITestResultAdaptor result)
            {
                var report = new StringBuilder();
                report.AppendLine($"total={result.PassCount + result.FailCount + result.SkipCount + result.InconclusiveCount} passed={result.PassCount} failed={result.FailCount} skipped={result.SkipCount}");
                Collect(result, report);
                File.WriteAllText(ReportPath, report.ToString());
            }

            public void TestStarted(ITestAdaptor test) { }

            public void TestFinished(ITestResultAdaptor result) { }

            static void Collect(ITestResultAdaptor result, StringBuilder report)
            {
                if (!result.HasChildren)
                {
                    report.AppendLine($"{result.TestStatus} {result.FullName} {result.Message}");
                    return;
                }
                foreach (var child in result.Children)
                    Collect(child, report);
            }
        }
    }
}

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using CallStackRecorder.Models;
using CallStackRecorder.Serialization;

namespace CallStackRecorder.IntegrationTests
{
    internal static class Log
    {
        private static readonly object Gate = new object();
        private static StreamWriter _file;

        public static void OpenFile(string path)
        {
            _file = new StreamWriter(path, append: false, new UTF8Encoding(false)) { AutoFlush = true };
        }

        public static DateTime LastActivityUtc { get; private set; } = DateTime.UtcNow;

        public static void Info(string message)
        {
            var line = $"[{DateTime.Now:HH:mm:ss.fff}] {message}";
            lock (Gate)
            {
                LastActivityUtc = DateTime.UtcNow;
                Console.WriteLine(line);
                _file?.WriteLine(line);
            }
        }
    }

    /// <summary>Outcome of one scenario: every check, passed or failed, plus observations worth documenting.</summary>
    internal sealed class ScenarioResult
    {
        public ScenarioResult(string name, params string[] criteria)
        {
            Name = name;
            Criteria = criteria;
        }

        public string Name { get; }

        public string[] Criteria { get; }

        public List<string> Checks { get; } = new List<string>();

        public List<string> Notes { get; } = new List<string>();

        public int Failures { get; private set; }

        public string Error { get; set; }

        public bool Passed => Failures == 0 && Error == null;

        public bool Check(bool condition, string description)
        {
            Checks.Add((condition ? "PASS " : "FAIL ") + description);
            Log.Info((condition ? "  PASS " : "  FAIL ") + description);
            if (!condition)
            {
                Failures++;
            }

            return condition;
        }

        public void Note(string text)
        {
            Notes.Add(text);
            Log.Info("  note: " + text);
        }
    }

    internal static class RecordingFile
    {
        /// <summary>Reads every line; the file may still be open for writing by Visual Studio.</summary>
        public static List<CallStackRecord> Read(string path)
        {
            using (var reader = new StreamReader(new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)))
            {
                return reader.ReadToEnd()
                    .Split(new[] { '\n' }, StringSplitOptions.RemoveEmptyEntries)
                    .Select(RecordSerializer.Deserialize)
                    .ToList();
            }
        }

        public static string RawText(string path)
        {
            using (var reader = new StreamReader(new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)))
            {
                return reader.ReadToEnd();
            }
        }
    }

    internal static class Report
    {
        public static string Write(string path, IReadOnlyList<ScenarioResult> results, string environment)
        {
            var text = new StringBuilder();
            text.AppendLine("# Call Stack Recorder - integration test results");
            text.AppendLine();
            text.AppendLine(environment);
            text.AppendLine();
            text.AppendLine("| Scenario | Acceptance criteria | Result | Checks |");
            text.AppendLine("|---|---|---|---|");
            foreach (var result in results)
            {
                var outcome = result.Error != null ? "ERROR" : result.Passed ? "PASS" : "FAIL";
                text.AppendLine($"| {result.Name} | {string.Join(", ", result.Criteria)} | {outcome} | {result.Checks.Count - result.Failures}/{result.Checks.Count} |");
            }

            foreach (var result in results)
            {
                text.AppendLine();
                text.AppendLine("## " + result.Name);
                text.AppendLine();
                if (result.Error != null)
                {
                    text.AppendLine("**Error:** " + result.Error);
                    text.AppendLine();
                }

                foreach (var check in result.Checks)
                {
                    text.AppendLine("- " + check);
                }

                if (result.Notes.Count > 0)
                {
                    text.AppendLine();
                    text.AppendLine("Observations:");
                    text.AppendLine();
                    text.AppendLine("```");
                    foreach (var note in result.Notes)
                    {
                        text.AppendLine(note);
                    }

                    text.AppendLine("```");
                }
            }

            File.WriteAllText(path, text.ToString(), new UTF8Encoding(false));
            return text.ToString();
        }
    }
}

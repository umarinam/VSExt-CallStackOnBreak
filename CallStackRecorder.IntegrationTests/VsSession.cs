using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using EnvDTE;
using EnvDTE80;
using EnvDTE90a;
using DiagProcess = System.Diagnostics.Process;
using Thread = System.Threading.Thread;

namespace CallStackRecorder.IntegrationTests
{
    /// <summary>A frame as the harness reads it from the debugger, independently of the extension.</summary>
    internal sealed class DteFrame
    {
        public string Function { get; set; }

        public string Module { get; set; }

        public string File { get; set; }

        public int? Line { get; set; }

        public string Language { get; set; }

        public override string ToString() => $"{Module}!{Function} [{Language}] {File}({Line})";
    }

    /// <summary>Drives one Visual Studio instance through out-of-process DTE automation.</summary>
    internal sealed class VsSession
    {
        public const string CommandSet = "{3bdc8338-b680-4c80-852a-a9e72045ffc0}";
        public const int StartRecording = 0x0100;
        public const int StopRecording = 0x0101;
        public const int OpenRecordingFile = 0x0102;
        public const int OpenOutputFolder = 0x0103;
        public const string PaneName = "Call Stack Recorder";

        private VsSession(DiagProcess process, DTE2 dte)
        {
            Process = process;
            Dte = dte;
        }

        public DiagProcess Process { get; }

        public DTE2 Dte { get; }

        public dbgDebugMode Mode => Dte.Debugger.CurrentMode;

        public static VsSession Launch(string devenv, string rootSuffix, string solution, TimeSpan timeout)
        {
            var process = DiagProcess.Start(devenv, $"/rootsuffix {rootSuffix} \"{solution}\"");
            Log.Info($"Started devenv.exe /rootsuffix {rootSuffix} (pid {process.Id}).");
            return Connect(process, timeout);
        }

        public static VsSession Connect(DiagProcess process, TimeSpan timeout)
        {
            var dte = Wait.Until(() => RunningObjectTable.FindDte(process.Id) as DTE2, timeout, "DTE of devenv " + process.Id);
            return new VsSession(process, dte);
        }

        public void WaitForSolution(int expectedProjects, TimeSpan timeout)
        {
            Wait.Until(() => Dte.Solution.IsOpen && CountProjects() >= expectedProjects, timeout, "solution to load");
        }

        public int Build()
        {
            var build = Dte.Solution.SolutionBuild;
            build.Build(WaitForBuildToFinish: true);
            return build.LastBuildInfo; // Number of projects that failed.
        }

        public void SetStartupProject(string projectFileName)
        {
            var project = AllProjects().First(p => string.Equals(Path.GetFileName(SafeFullName(p)), projectFileName, StringComparison.OrdinalIgnoreCase));
            Dte.Solution.SolutionBuild.StartupProjects = project.UniqueName;
        }

        public void ClearBreakpoints()
        {
            foreach (var breakpoint in Dte.Debugger.Breakpoints.Cast<Breakpoint>().ToList())
            {
                breakpoint.Delete();
            }
        }

        public void AddBreakpoint(string file, int line)
        {
            Dte.Debugger.Breakpoints.Add(File: file, Line: line);
        }

        public void Raise(int commandId)
        {
            object customIn = null;
            object customOut = null;
            Dte.Commands.Raise(CommandSet, commandId, ref customIn, ref customOut);
        }

        public bool IsCommandEnabled(int commandId)
        {
            return Dte.Commands.Item(CommandSet, commandId).IsAvailable;
        }

        public object GetOption(string name) => Dte.get_Properties("Call Stack Recorder", "General").Item(name).Value;

        public void SetOption(string name, object value)
        {
            Dte.get_Properties("Call Stack Recorder", "General").Item(name).Value = value;
        }

        public string ReadPane()
        {
            try
            {
                var pane = Dte.ToolWindows.OutputWindow.OutputWindowPanes.Item(PaneName);
                var document = pane.TextDocument;
                return document.StartPoint.CreateEditPoint().GetText(document.EndPoint);
            }
            catch (ArgumentException)
            {
                return string.Empty; // Pane not created yet.
            }
        }

        /// <summary>Number of "... #N captured" lines in the pane.</summary>
        public int CapturedLines() => Regex.Matches(ReadPane(), @"#\d+ captured").Count;

        public void WaitForCapturedLines(int expected, TimeSpan timeout)
        {
            Wait.Until(() => CapturedLines() >= expected, timeout, $"{expected} captured line(s) in the Output pane");
        }

        /// <summary>The path printed on the last "Output: " line of the pane.</summary>
        public string LastOutputPath()
        {
            var match = Regex.Matches(ReadPane(), @"^Output: (.+?)\r?$", RegexOptions.Multiline).Cast<Match>().LastOrDefault();
            return match?.Groups[1].Value.Trim();
        }

        /// <summary>Continues (or starts debugging) and returns once the debugger breaks or debugging ends.</summary>
        public dbgDebugMode Go()
        {
            Dte.Debugger.Go(WaitForBreakOrEnd: true);
            return Mode;
        }

        public dbgDebugMode StepOver()
        {
            Dte.Debugger.StepOver(WaitForBreakOrEnd: true);
            return Mode;
        }

        public dbgDebugMode StepInto()
        {
            Dte.Debugger.StepInto(WaitForBreakOrEnd: true);
            return Mode;
        }

        public dbgDebugMode StepOut()
        {
            Dte.Debugger.StepOut(WaitForBreakOrEnd: true);
            return Mode;
        }

        public void WaitForMode(dbgDebugMode mode, TimeSpan timeout)
        {
            Wait.Until(() => Mode == mode, timeout, "debugger mode " + mode);
        }

        public void AttachTo(int processId)
        {
            var target = Dte.Debugger.LocalProcesses.Cast<EnvDTE.Process>().FirstOrDefault(p => p.ProcessID == processId)
                ?? throw new InvalidOperationException("Process " + processId + " is not in Debugger.LocalProcesses.");
            target.Attach();
        }

        /// <summary>Reads the current thread's stack straight from the debugger (what the Call Stack window shows).</summary>
        public List<DteFrame> ReadStack()
        {
            var frames = new List<DteFrame>();
            foreach (StackFrame frame in Dte.Debugger.CurrentThread.StackFrames)
            {
                var item = new DteFrame { Function = frame.FunctionName, Module = frame.Module, Language = frame.Language };
                if (frame is StackFrame2 frame2)
                {
                    // E_FAIL means "no line information" for frames without symbols.
                    var file = Try(() => frame2.FileName);
                    var line = Try(() => frame2.LineNumber);
                    item.File = string.IsNullOrEmpty(file) ? null : file;
                    item.Line = line > 0 ? (int?)line : null;
                }

                frames.Add(item);
            }

            return frames;
        }

        public bool IsDocumentOpen(string path)
        {
            return Dte.Documents.Cast<Document>().Any(d => string.Equals(d.FullName, path, StringComparison.OrdinalIgnoreCase));
        }

        public void CloseAllDocuments()
        {
            foreach (var document in Dte.Documents.Cast<Document>().ToList())
            {
                document.Close(vsSaveChanges.vsSaveChangesNo);
            }
        }

        public void Quit(TimeSpan timeout)
        {
            try
            {
                Dte.Quit();
            }
            catch (Exception ex)
            {
                Log.Info("DTE.Quit failed: " + ex.Message);
            }

            if (!Process.WaitForExit((int)timeout.TotalMilliseconds))
            {
                Log.Info("devenv did not exit; killing it.");
                Process.Kill();
            }
        }

        private static T Try<T>(Func<T> read)
        {
            try
            {
                return read();
            }
            catch (System.Runtime.InteropServices.COMException)
            {
                return default;
            }
        }

        private int CountProjects() => AllProjects().Count();

        private IEnumerable<Project> AllProjects()
        {
            foreach (Project project in Dte.Solution.Projects)
            {
                if (!string.IsNullOrEmpty(SafeFullName(project)))
                {
                    yield return project;
                }
            }
        }

        private static string SafeFullName(Project project)
        {
            try
            {
                return project.FullName;
            }
            catch (Exception)
            {
                return null;
            }
        }
    }

    internal static class Wait
    {
        public static T Until<T>(Func<T> probe, TimeSpan timeout, string what)
            where T : class
        {
            var deadline = DateTime.UtcNow + timeout;
            Exception last = null;
            while (DateTime.UtcNow < deadline)
            {
                try
                {
                    var value = probe();
                    if (value != null)
                    {
                        return value;
                    }
                }
                catch (Exception ex)
                {
                    last = ex;
                }

                Thread.Sleep(250);
            }

            throw new TimeoutException($"Timed out after {timeout.TotalSeconds:0}s waiting for {what}." + (last == null ? string.Empty : " Last error: " + last.Message));
        }

        public static void Until(Func<bool> condition, TimeSpan timeout, string what)
        {
            Until(() => condition() ? new object() : null, timeout, what);
        }
    }
}

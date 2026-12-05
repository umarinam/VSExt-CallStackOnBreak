using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using CallStackRecorder.Models;
using EnvDTE;
using DiagProcess = System.Diagnostics.Process;
using ProcessStartInfo = System.Diagnostics.ProcessStartInfo;
using Thread = System.Threading.Thread;

namespace CallStackRecorder.IntegrationTests
{
    /// <summary>
    /// End-to-end scenarios. Each one sets breakpoints in a sample application, drives the debugger and the
    /// extension's commands through DTE, then checks the JSON Lines file the extension wrote.
    /// </summary>
    internal sealed class Scenarios
    {
        private static readonly TimeSpan Short = TimeSpan.FromSeconds(20);
        private static readonly TimeSpan Long = TimeSpan.FromSeconds(90);

        private readonly string _samples;
        private VsSession _vs;

        public Scenarios(VsSession vs, string samplesDirectory)
        {
            _vs = vs;
            _samples = samplesDirectory;
        }

        /// <summary>Switches to a relaunched Visual Studio instance.</summary>
        public void Use(VsSession vs) => _vs = vs;

        private string ManagedNestedSource => Path.Combine(_samples, "ManagedNested", "Program.cs");

        private string RepeatedSource => Path.Combine(_samples, "RepeatedBreakpoint", "Program.cs");

        private string RepeatedExe => Path.Combine(_samples, "RepeatedBreakpoint", "bin", "Debug", "net48", "RepeatedBreakpoint.exe");

        private string ThreadsSource => Path.Combine(_samples, "MultiThreaded", "Program.cs");

        private string NativeSource => Path.Combine(_samples, "NativeNested", "main.cpp");

        private string MixedSource => Path.Combine(_samples, "MixedMode.ManagedLib", "Processor.cs");

        // FR-01, FR-07, FR-08: menu placement and command names.
        public void MenuAndCommands(ScenarioResult r)
        {
            dynamic commandBars = _vs.Dte.CommandBars;
            dynamic tools = commandBars["Tools"];
            dynamic recorderMenu = null;
            foreach (dynamic control in tools.Controls)
            {
                if (((string)control.Caption).Replace("&", string.Empty) == "Call Stack Recorder")
                {
                    recorderMenu = control;
                }
            }

            r.Check(recorderMenu != null, "Tools menu contains a 'Call Stack Recorder' submenu");
            if (recorderMenu != null)
            {
                var captions = new List<string>();
                foreach (dynamic control in recorderMenu.Controls)
                {
                    captions.Add(((string)control.Caption).Replace("&", string.Empty));
                }

                r.Note("Tools > Call Stack Recorder: " + string.Join(" | ", captions));
                r.Check(captions.SequenceEqual(new[] { "Start Recording", "Stop Recording", "Open Current Recording File", "Open Output Folder" }),
                    "submenu items: Start Recording, Stop Recording, Open Current Recording File, Open Output Folder");
            }

            foreach (var name in new[] { "CallStackRecorder.StartRecording", "CallStackRecorder.StopRecording", "CallStackRecorder.OpenCurrentRecordingFile", "CallStackRecorder.OpenOutputFolder" })
            {
                Command command = null;
                try
                {
                    command = _vs.Dte.Commands.Item(name);
                }
                catch (ArgumentException)
                {
                }

                r.Check(command != null, $"command '{name}' is available to the Command Window and DTE.ExecuteCommand");
            }
        }

        // AC-01, AC-05, AC-07, AC-09, AC-17, AC-18, FR-09
        public void ManagedLaunched(ScenarioResult r)
        {
            var line = Marker(ManagedNestedSource, "managed-level3");
            Prepare("ManagedNested.csproj", (ManagedNestedSource, line));
            var path = StartRecording(r);

            r.Check(GoAndWaitForCapture(1) == dbgDebugMode.dbgBreakMode, "debugger stopped at the breakpoint in Level3");
            var debuggerStack = _vs.ReadStack();
            var capturedAfterHit = _vs.CapturedLines();

            Thread.Sleep(2000);
            r.Check(_vs.Mode == dbgDebugMode.dbgBreakMode, "AC-17: Visual Studio is still stopped 2 s after the capture (the extension did not resume)");

            _vs.StepOver();
            _vs.StepInto();
            _vs.StepOut();
            Thread.Sleep(500);
            r.Check(RecordingFile.Read(path).Count == 1 && _vs.CapturedLines() == capturedAfterHit, "AC-09: Step Over, Step Into and Step Out added no records");

            r.Check(_vs.Go() == dbgDebugMode.dbgDesignMode, "program ran to completion");
            StopRecording(r);

            var records = RecordingFile.Read(path);
            r.Check(records.Count == 1, $"AC-01: one breakpoint hit produced one record (got {records.Count})");
            if (records.Count == 0)
            {
                return;
            }

            var record = records[0];
            NoteFrames(r, record);
            r.Check(record.HitNumber == 1 && record.BreakReason == BreakReason.Breakpoint, "hit number 1, break reason Breakpoint");
            r.Check(record.ProcessName == "ManagedNested.exe" && record.ProcessId > 0, $"process metadata ({record.ProcessName}, {record.ProcessId})");
            r.Check(record.ThreadId > 0, $"thread id {record.ThreadId}, name '{record.ThreadName}'");
            r.Check(Guid.TryParse(record.SessionId, out _), "session id is a GUID");
            r.Check(record.TimestampUtc > DateTime.UtcNow.AddMinutes(-10) && record.TimestampUtc <= DateTime.UtcNow, "timestamp is recent UTC");
            ExpectChain(r, record, "Level3", "Level2", "Level1", "Main");
            r.Check(record.Frames.Take(4).All(f => f.Language == "C#"), "AC-05: managed frames have language C#");
            r.Check(SameFile(record.Frames[0].File, ManagedNestedSource) && record.Frames[0].Line == line, $"AC-07: frame 0 is Program.cs line {line} (got {record.Frames[0].File}:{record.Frames[0].Line})");
            r.Check(record.Frames.Take(4).All(f => f.Line > 0 && SameFile(f.File, ManagedNestedSource)), "AC-07: every user frame has a source file and line");
            r.Check(record.Breakpoint != null && SameFile(record.Breakpoint.File, ManagedNestedSource) && record.Breakpoint.Line == line, $"breakpoint location recorded ({record.Breakpoint?.File}:{record.Breakpoint?.Line}, function '{record.Breakpoint?.Function}')");
            CompareWithDebugger(r, record, debuggerStack);

            var pane = _vs.ReadPane();
            r.Check(Regex.IsMatch(pane, @"\[\d\d:\d\d:\d\d\.\d{3}\] Recording started\."), "FR-09: pane shows timestamped 'Recording started.'");
            r.Check(Regex.IsMatch(pane, @"\[\d\d:\d\d:\d\d\.\d{3}\] Breakpoint #1 captured - " + record.FrameCount + " frames?\\."), "FR-09: pane shows 'Breakpoint #1 captured - N frames.'");
            r.Check(Regex.IsMatch(pane, @"Recording stopped\.\r?\nTotal breakpoint hits: 1\r?\nOutput: " + Regex.Escape(path)), "FR-07/FR-09: pane shows stop summary with total and output path");
            r.Check(!pane.Contains(record.Frames[1].Function + " ") || !pane.Contains("    #1 "), "FR-09: frames are not printed to the pane by default");
        }

        // AC-02, AC-03
        public void RepeatedAndMultipleBreakpoints(ScenarioResult r)
        {
            var callerLine = Marker(RepeatedSource, "repeated-caller");
            var persistLine = Marker(RepeatedSource, "repeated-persist");
            Prepare("RepeatedBreakpoint.csproj", (RepeatedSource, callerLine), (RepeatedSource, persistLine));
            var path = StartRecording(r);
            var baseline = Captured();

            var breaks = RunToEnd(100);
            _vs.WaitForCapturedLines(baseline + breaks, Short);
            StopRecording(r);

            var records = RecordingFile.Read(path);
            r.Check(breaks == 40, $"debugger broke 40 times (20 iterations x 2 breakpoints), got {breaks}");
            r.Check(records.Count == 40, $"AC-02/AC-03: 40 independent records (got {records.Count})");
            r.Check(records.Select(x => x.HitNumber).SequenceEqual(Enumerable.Range(1, records.Count).Select(i => (long)i)), "hit numbers are 1..N in file order");
            r.Check(records.Zip(records.Skip(1), (a, b) => a.TimestampUtc <= b.TimestampUtc).All(ok => ok), "AC-03: timestamps are chronological");

            var alternating = records.Select((x, i) => i % 2 == 0
                ? Fn(x, 0).Contains("Main") && x.Frames[0].Line == callerLine
                : Fn(x, 0).Contains("Persist") && x.Frames[0].Line == persistLine && Fn(x, 1).Contains("Main")).All(ok => ok);
            r.Check(alternating, "AC-03: records alternate Main (loop) / Persist exactly in hit order");

            var persist = records.Where((x, i) => i % 2 == 1).ToList();
            r.Check(persist.Count == 20, $"AC-02: the Persist breakpoint has 20 records although its stacks are identical (got {persist.Count})");
            var distinctStacks = persist.Select(x => string.Join("|", x.Frames.Select(f => f.Function + ":" + f.Line))).Distinct().Count();
            r.Check(distinctStacks == 1, "AC-02: the 20 Persist stacks are identical and none was deduplicated");
            var hitCounts = persist.Select(x => x.Breakpoint?.HitCount).ToList();
            r.Note("Persist breakpoint hitCount values reported by the debugger: " + string.Join(",", hitCounts.Select(h => h?.ToString() ?? "null")));
            r.Check(hitCounts.SequenceEqual(Enumerable.Range(1, 20).Select(i => (int?)i)), "breakpoint.hitCount counts 1..20 for the Persist breakpoint");
        }

        // AC-10, AC-11, AC-16
        public void StartStopRestartDuringSession(ScenarioResult r)
        {
            var persistLine = Marker(RepeatedSource, "repeated-persist");
            Prepare("RepeatedBreakpoint.csproj", (RepeatedSource, persistLine));
            r.Check(!_vs.IsCommandEnabled(VsSession.StopRecording), "not recording before the scenario");

            r.Check(_vs.Go() == dbgDebugMode.dbgBreakMode, "hit 1 reached before recording starts");
            var first = StartRecording(r);
            r.Check(_vs.ReadPane().Contains("The debugger is already stopped; this break is not recorded."), "AC-16: starting while stopped explains that the current break is not recorded");

            for (var i = 0; i < 9; i++)
            {
                r.Check(GoAndWaitForCapture(1) == dbgDebugMode.dbgBreakMode, $"hit {i + 2} (recording)");
            }

            WaitForRecords(first, 9);
            StopRecording(r);
            r.Check(_vs.Mode == dbgDebugMode.dbgBreakMode, "AC-10: Stop Recording left the debugger stopped at the breakpoint");
            r.Check(!_vs.IsCommandEnabled(VsSession.StopRecording) && _vs.IsCommandEnabled(VsSession.StartRecording), "command states: Start enabled, Stop disabled");

            for (var i = 0; i < 5; i++)
            {
                r.Check(_vs.Go() == dbgDebugMode.dbgBreakMode, $"hit {i + 11} (not recording)");
            }

            Thread.Sleep(500);
            r.Check(RecordingFile.Read(first).Count == 9, "AC-10: no records were added after Stop Recording");

            var second = StartRecording(r);
            r.Check(!string.Equals(first, second, StringComparison.OrdinalIgnoreCase), $"AC-11: restarting created a new file ({Path.GetFileName(second)})");
            for (var i = 0; i < 5; i++)
            {
                r.Check(_vs.Go() == dbgDebugMode.dbgBreakMode, $"hit {i + 16} (recording again)");
            }

            WaitForRecords(second, 5);
            r.Check(_vs.Go() == dbgDebugMode.dbgDesignMode, "program ran to completion");
            StopRecording(r);

            var a = RecordingFile.Read(first);
            var b = RecordingFile.Read(second);
            r.Check(a.Count == 9 && b.Count == 5, $"first file has 9 records, second has 5 (got {a.Count}, {b.Count})");
            r.Check(a.Select(x => x.HitNumber).SequenceEqual(Enumerable.Range(1, 9).Select(i => (long)i)) && b.Select(x => x.HitNumber).SequenceEqual(Enumerable.Range(1, 5).Select(i => (long)i)), "hit numbers restart at 1 in the new session");
            r.Check(a.Select(x => x.SessionId).Distinct().Count() == 1 && b.Select(x => x.SessionId).Distinct().Count() == 1 && a[0].SessionId != b[0].SessionId, "AC-11: each file has its own session id");
            r.Note("first session breakpoint hitCounts: " + string.Join(",", a.Select(x => x.Breakpoint?.HitCount)));
            r.Note("second session breakpoint hitCounts: " + string.Join(",", b.Select(x => x.Breakpoint?.HitCount)));
            r.Check(a.Select(x => x.Breakpoint?.HitCount).SequenceEqual(Enumerable.Range(2, 9).Select(i => (int?)i)), "AC-16: the first session recorded debugger hits 2..10 (hit 1 happened before Start Recording)");
            r.Check(b.Select(x => x.Breakpoint?.HitCount).SequenceEqual(Enumerable.Range(16, 5).Select(i => (int?)i)), "AC-10/AC-11: hits 11..15 were skipped; the second session recorded hits 16..20");
        }

        // AC-13
        public void MultiThreaded(ScenarioResult r)
        {
            var line = Marker(ThreadsSource, "threads");
            Prepare("MultiThreaded.csproj", (ThreadsSource, line));
            var path = StartRecording(r);
            var baseline = Captured();

            var breaks = RunToEnd(20);
            _vs.WaitForCapturedLines(baseline + breaks, Short);
            StopRecording(r);

            var records = RecordingFile.Read(path);
            r.Check(breaks == 3 && records.Count == 3, $"three threads hit the breakpoint: 3 breaks and 3 records (got {breaks}, {records.Count})");

            var log = Path.Combine(Path.GetTempPath(), "CallStackRecorderSamples", "MultiThreaded.threads.txt");
            var actual = File.ReadAllLines(log).Where(l => l.Contains("=")).ToDictionary(l => l.Split('=')[0], l => int.Parse(l.Split('=')[1]));
            foreach (var record in records)
            {
                r.Note($"hit {record.HitNumber}: thread {record.ThreadId} '{record.ThreadName}', frames {string.Join(" <- ", record.Frames.Take(3).Select(f => f.Function))}");
            }

            r.Check(new HashSet<string>(records.Select(x => x.ThreadName)).SetEquals(new[] { "Worker-1", "Worker-2", "Worker-3" }), "AC-13: thread names are Worker-1, Worker-2 and Worker-3");
            r.Check(records.All(x => x.ThreadName != null && actual.TryGetValue(x.ThreadName, out var id) && id == x.ThreadId), "AC-13: each record's thread id is the OS thread id that thread reported for itself");
            r.Check(records.All(x => Fn(x, 0).Contains("DoWork") && Fn(x, 1).Contains("Worker")), "each stack starts DoWork <- Worker on its own thread");
        }

        // AC-04, AC-07, AC-08, AC-18
        public void NativeWithModuleWithoutSymbols(ScenarioResult r)
        {
            var line = Marker(NativeSource, "native-level3");
            Prepare("NativeNested.vcxproj", (NativeSource, line));
            var path = StartRecording(r);

            r.Check(GoAndWaitForCapture(1) == dbgDebugMode.dbgBreakMode, "debugger stopped at the native breakpoint");
            var debuggerStack = _vs.ReadStack();
            r.Check(_vs.Go() == dbgDebugMode.dbgDesignMode, "program ran to completion");
            StopRecording(r);

            var records = RecordingFile.Read(path);
            r.Check(records.Count == 1, $"one record (got {records.Count})");
            if (records.Count == 0)
            {
                return;
            }

            var record = records[0];
            NoteFrames(r, record);
            r.Check(Fn(record, 0).Contains("Level3") && record.Frames[0].Language == "C++", "AC-04: frame 0 is the native Level3, language C++");
            r.Check(SameFile(record.Frames[0].File, NativeSource) && record.Frames[0].Line == line, $"AC-07: frame 0 is main.cpp line {line} (got {record.Frames[0].File}:{record.Frames[0].Line})");

            var noSymbols = record.Frames.FindIndex(f => (f.Module ?? string.Empty).IndexOf("NoSymbolsLib", StringComparison.OrdinalIgnoreCase) >= 0 || (f.Function ?? string.Empty).IndexOf("NoSymbolsLib", StringComparison.OrdinalIgnoreCase) >= 0);
            r.Check(noSymbols > 0, "AC-08: the frame in NoSymbolsLib.dll (no PDB) is recorded, not dropped");
            if (noSymbols > 0)
            {
                var frame = record.Frames[noSymbols];
                r.Check(frame.File == null && frame.Line == null, "AC-08: the frame without symbols has null file and line (nothing inferred)");
                r.Check(frame.Module != null, $"AC-08: its module name is kept ({frame.Module})");
                var callers = record.Frames.Skip(noSymbols + 1).ToList();
                r.Check(callers.Any(f => (f.Function ?? string.Empty).Contains("Level2") && f.Line > 0)
                        && callers.Any(f => (f.Function ?? string.Empty).Contains("Level1") && f.Line > 0)
                        && callers.Any(f => (f.Function ?? string.Empty).Contains("main") && f.Line > 0),
                    "AC-08: Level2, Level1 and main below the symbol-less frame still have source lines");
            }

            r.Check(record.CaptureWarnings.Any(w => w.Contains("have no source location")), "AC-08: a warning summarises frames without source location");
            CompareWithDebugger(r, record, debuggerStack);
        }

        // AC-06, AC-18
        public void MixedMode(ScenarioResult r)
        {
            var line = Marker(MixedSource, "mixed-csharp");
            Prepare("MixedMode.vcxproj", (MixedSource, line));
            var path = StartRecording(r);

            r.Check(GoAndWaitForCapture(1) == dbgDebugMode.dbgBreakMode, "debugger stopped in the C# library called from C++/CLI");
            var debuggerStack = _vs.ReadStack();
            r.Check(_vs.Go() == dbgDebugMode.dbgDesignMode, "program ran to completion");
            StopRecording(r);

            var records = RecordingFile.Read(path);
            r.Check(records.Count == 1, $"one record (got {records.Count})");
            if (records.Count == 0)
            {
                return;
            }

            var record = records[0];
            NoteFrames(r, record);
            int Find(string text) => record.Frames.FindIndex(f => (f.Function ?? string.Empty).Contains(text));
            var transform = Find("Processor.Transform");
            var process = Find("Processor.Process");
            var bridge = Find("CallManagedLibrary");
            var native = Find("NativeLayer");
            var main = Find("main");
            r.Check(transform == 0 && record.Frames[0].Language == "C#" && record.Frames[0].Line == line, "AC-06: frame 0 is C# Transform at the breakpoint line");
            r.Check(process > transform && record.Frames[process].Language == "C#", "AC-06: C# Process frame follows");
            r.Check(bridge > process && record.Frames[bridge].Language == "C++" && record.Frames[bridge].Line > 0, "AC-06: managed C++/CLI CallManagedLibrary frame with source line");
            r.Check(native > bridge && record.Frames[native].Language == "C++" && record.Frames[native].Line > 0, "AC-06: native C++ NativeLayer frame with source line");
            r.Check(main > native, "AC-06: main is below NativeLayer");
            CompareWithDebugger(r, record, debuggerStack);
        }

        // AC-15
        public void AttachToRunningProcess(ScenarioResult r)
        {
            var persistLine = Marker(RepeatedSource, "repeated-persist");
            Prepare(null, (RepeatedSource, persistLine));
            using (var app = StartWaitingApp(5, out var goFile))
            {
                var path = StartRecording(r);
                var baseline = Captured();
                _vs.AttachTo(app.Id);
                _vs.WaitForMode(dbgDebugMode.dbgRunMode, Long);
                Thread.Sleep(1500); // Let the debugger bind the breakpoint.
                File.WriteAllText(goFile, "go");

                _vs.WaitForMode(dbgDebugMode.dbgBreakMode, Long);
                var breaks = 1 + RunToEnd(20);
                _vs.WaitForCapturedLines(baseline + breaks, Short);
                StopRecording(r);

                var records = RecordingFile.Read(path);
                r.Check(breaks == 5 && records.Count == 5, $"AC-15: 5 hits after attaching, 5 records (got {breaks}, {records.Count})");
                r.Check(records.All(x => x.ProcessId == app.Id && x.ProcessName == "RepeatedBreakpoint.exe"), $"AC-15: records name the attached process (pid {app.Id})");
                r.Check(records.All(x => Fn(x, 0).Contains("Persist") && x.Frames[0].Line == persistLine), "AC-15: frames captured with source lines");
            }
        }

        // AC-12 (debugged application crashes)
        public void DebuggeeCrash(ScenarioResult r)
        {
            var persistLine = Marker(RepeatedSource, "repeated-persist");
            Prepare(null, (RepeatedSource, persistLine));
            using (var app = StartWaitingApp(20, out var goFile))
            {
                var path = StartRecording(r);
                var baseline = Captured();
                _vs.AttachTo(app.Id);
                _vs.WaitForMode(dbgDebugMode.dbgRunMode, Long);
                Thread.Sleep(1500);
                File.WriteAllText(goFile, "go");
                _vs.WaitForMode(dbgDebugMode.dbgBreakMode, Long);
                _vs.Go();
                _vs.Go();
                _vs.WaitForCapturedLines(baseline + 3, Short);

                app.Kill(); // Simulated crash while stopped at the third hit.
                _vs.WaitForMode(dbgDebugMode.dbgDesignMode, Long);

                // Read while the extension still has the file open: this is what a crash leaves behind.
                var raw = RecordingFile.RawText(path);
                List<CallStackRecord> records = null;
                r.Check(TryRead(path, out records), "AC-12: every line of the file is complete, valid JSON after the crash");
                r.Check(records?.Count == 3 && raw.EndsWith("\n", StringComparison.Ordinal), $"AC-12: the 3 records written before the crash are in the file (got {records?.Count})");
                r.Check(_vs.ReadPane().Contains("Debugging ended. Still recording (3 hits so far)."), "pane reports the end of debugging while still recording");
                StopRecording(r);
                r.Check(_vs.ReadPane().Contains("Total breakpoint hits: 3"), "stop summary counts 3 hits");
            }
        }

        // AC-14
        public void InvalidOutputDirectory(ScenarioResult r)
        {
            var original = (string)_vs.GetOption("OutputDirectory");
            var drive = UnusedDriveLetter();
            try
            {
                foreach (var invalid in new[] { drive + @":\CallStackRecorder\Sessions", @"C:\bad|folder", "relative\\folder" })
                {
                    _vs.SetOption("OutputDirectory", invalid);
                    var before = Count(_vs.ReadPane(), "Recording not started.");
                    _vs.Raise(VsSession.StartRecording);
                    Wait.Until(() => Count(_vs.ReadPane(), "Recording not started.") > before, Short, "error message");
                    var message = _vs.ReadPane().Split('\n').Last(l => l.Contains("Recording not started.")).Trim();
                    r.Note(message);
                    r.Check(!_vs.IsCommandEnabled(VsSession.StopRecording), $"AC-14: '{invalid}' reported in the pane and nothing is recording");
                }

                r.Check(_vs.Dte.Debugger.CurrentMode == dbgDebugMode.dbgDesignMode, "AC-14: Visual Studio still responds to automation");
            }
            finally
            {
                _vs.SetOption("OutputDirectory", original);
            }

            var path = StartRecording(r);
            StopRecording(r);
            r.Check(File.Exists(path), "recording works again once the setting is fixed");
        }

        // Option: Record non-breakpoint breaks
        public void NonBreakpointBreaksOption(ScenarioResult r)
        {
            var line = Marker(ManagedNestedSource, "managed-level3");
            Prepare("ManagedNested.csproj", (ManagedNestedSource, line));
            _vs.SetOption("RecordNonBreakpointBreaks", true);
            try
            {
                var path = StartRecording(r);
                GoAndWaitForCapture(1);
                var baseline = Captured();
                _vs.StepOver();
                _vs.WaitForCapturedLines(baseline + 1, Short);
                _vs.Go();
                StopRecording(r);

                var records = RecordingFile.Read(path);
                r.Check(records.Count == 2, $"breakpoint hit and step both recorded when the option is on (got {records.Count})");
                if (records.Count == 2)
                {
                    r.Check(records[0].BreakReason == BreakReason.Breakpoint && records[0].Breakpoint != null, "first record: Breakpoint with breakpoint info");
                    r.Check(records[1].BreakReason == BreakReason.Step && records[1].Breakpoint == null, "second record: Step without breakpoint info");
                    r.Check(records[1].Frames[0].Line == line + 1, $"step record is on the next line ({records[1].Frames[0].Line})");
                }
            }
            finally
            {
                _vs.SetOption("RecordNonBreakpointBreaks", false);
            }
        }

        // FR-08
        public void OpenCommands(ScenarioResult r)
        {
            var path = _vs.LastOutputPath();
            r.Check(_vs.IsCommandEnabled(VsSession.OpenRecordingFile), "Open Current Recording File is enabled after a recording");
            _vs.Raise(VsSession.OpenRecordingFile);
            var opened = TryWait(() => _vs.IsDocumentOpen(path), Short);
            r.Check(opened, $"FR-08: Open Current Recording File opened {Path.GetFileName(path)} in the editor");
            _vs.CloseAllDocuments();

            var folder = Path.GetDirectoryName(path);
            _vs.Raise(VsSession.OpenOutputFolder);
            var shown = TryWait(() => ExplorerWindows.CloseShowing(folder), Short);
            r.Check(shown, "FR-08: Open Output Folder opened File Explorer on the output folder (window closed again by the test)");
        }

        // Exception handling: "Visual Studio shuts down while recording". Closes the Experimental Instance.
        public void VisualStudioClosesWhileRecording(ScenarioResult r)
        {
            var persistLine = Marker(RepeatedSource, "repeated-persist");
            Prepare("RepeatedBreakpoint.csproj", (RepeatedSource, persistLine));
            var path = StartRecording(r);
            GoAndWaitForCapture(1);
            GoAndWaitForCapture(1);

            // Close while recording and while the debugger is stopped at a breakpoint.
            _vs.Dte.Quit();
            var exited = _vs.Process.WaitForExit(90000);
            r.Check(exited, "Visual Studio closed normally while recording (no hang)");
            r.Check(exited && _vs.Process.ExitCode == 0, $"devenv exit code 0 (got {(exited ? _vs.Process.ExitCode.ToString() : "still running")})");
            KillLeftoverSampleProcesses();

            r.Check(TryRead(path, out var records) && records.Count == 2, $"both records are in the file (got {records?.Count})");
            var released = false;
            try
            {
                using (new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
                {
                    released = true;
                }
            }
            catch (IOException)
            {
            }

            r.Check(released, "the recording file was closed (no handle left open)");
        }

        // AC-12 (Visual Studio itself crashes). Kills the Experimental Instance, so it must run last.
        public void VisualStudioCrash(ScenarioResult r)
        {
            var persistLine = Marker(RepeatedSource, "repeated-persist");
            Prepare("RepeatedBreakpoint.csproj", (RepeatedSource, persistLine));
            var path = StartRecording(r);
            GoAndWaitForCapture(1);
            GoAndWaitForCapture(1);
            GoAndWaitForCapture(1);

            _vs.Process.Kill();
            _vs.Process.WaitForExit(30000);
            Thread.Sleep(1000);
            KillLeftoverSampleProcesses();

            r.Check(TryRead(path, out var records), "AC-12: the file is intact after devenv.exe was killed");
            r.Check(records?.Count == 3, $"AC-12: all 3 records written before the crash survive (got {records?.Count})");
        }

        public void EnsureIdle()
        {
            try
            {
                if (_vs.Process.HasExited)
                {
                    return;
                }

                if (_vs.Mode != dbgDebugMode.dbgDesignMode)
                {
                    _vs.Dte.Debugger.Stop(WaitForDesignMode: true);
                }

                if (_vs.IsCommandEnabled(VsSession.StopRecording))
                {
                    _vs.Raise(VsSession.StopRecording);
                }
            }
            catch (Exception ex)
            {
                Log.Info("cleanup failed: " + ex.Message);
            }

            KillLeftoverSampleProcesses();
        }

        private void Prepare(string startupProject, params (string File, int Line)[] breakpoints)
        {
            EnsureIdle();
            _vs.ClearBreakpoints();
            foreach (var (file, line) in breakpoints)
            {
                _vs.AddBreakpoint(file, line);
            }

            if (startupProject != null)
            {
                _vs.SetStartupProject(startupProject);
            }
        }

        private string StartRecording(ScenarioResult r)
        {
            var before = Count(_vs.ReadPane(), "Recording started.");
            _vs.Raise(VsSession.StartRecording);
            Wait.Until(() => Count(_vs.ReadPane(), "Recording started.") > before, Short, "'Recording started.'");
            var path = _vs.LastOutputPath();
            r.Check(path != null && File.Exists(path), $"Start Recording created {Path.GetFileName(path)}");
            return path;
        }

        private void StopRecording(ScenarioResult r)
        {
            var before = Count(_vs.ReadPane(), "Recording stopped.");
            _vs.Raise(VsSession.StopRecording);
            Wait.Until(() => Count(_vs.ReadPane(), "Recording stopped.") > before, Short, "'Recording stopped.'");
        }

        private int RunToEnd(int maxBreaks)
        {
            var breaks = 0;
            while (_vs.Go() == dbgDebugMode.dbgBreakMode)
            {
                if (++breaks > maxBreaks)
                {
                    throw new InvalidOperationException($"More than {maxBreaks} breaks.");
                }
            }

            return breaks;
        }

        private int Captured() => _vs.CapturedLines();

        /// <summary>Continues, and if the debugger breaks, waits for the extension to report <paramref name="expected"/> new captures.</summary>
        private dbgDebugMode GoAndWaitForCapture(int expected)
        {
            var baseline = Captured();
            var mode = _vs.Go();
            if (mode == dbgDebugMode.dbgBreakMode)
            {
                _vs.WaitForCapturedLines(baseline + expected, Short);
            }

            return mode;
        }

        private static void WaitForRecords(string path, int count)
        {
            Wait.Until(() => RecordingFile.Read(path).Count >= count, Short, $"{count} records in {Path.GetFileName(path)}");
        }

        private DiagProcess StartWaitingApp(int iterations, out string goFile)
        {
            var folder = Path.Combine(Path.GetTempPath(), "CallStackRecorderSamples");
            Directory.CreateDirectory(folder);
            goFile = Path.Combine(folder, "go-" + Guid.NewGuid().ToString("N") + ".txt");
            var app = DiagProcess.Start(new ProcessStartInfo(RepeatedExe, $"--wait-for-file \"{goFile}\" --iterations {iterations}") { UseShellExecute = false, CreateNoWindow = true });
            Thread.Sleep(1000);
            Log.Info($"  started RepeatedBreakpoint.exe pid {app.Id} waiting for a debugger");
            return app;
        }

        private void KillLeftoverSampleProcesses()
        {
            var sampleRoot = Path.GetFullPath(_samples);
            foreach (var process in DiagProcess.GetProcesses())
            {
                try
                {
                    var file = process.MainModule?.FileName;
                    if (file != null && file.StartsWith(sampleRoot, StringComparison.OrdinalIgnoreCase))
                    {
                        Log.Info($"  killing leftover sample process {process.ProcessName} ({process.Id})");
                        process.Kill();
                    }
                }
                catch (Exception)
                {
                    // Access denied for other users' or elevated processes: not ours.
                }
            }
        }

        private static void CompareWithDebugger(ScenarioResult r, CallStackRecord record, List<DteFrame> debugger)
        {
            r.Check(record.FrameCount == debugger.Count, $"AC-18: recorded {record.FrameCount} frames, the debugger's call stack has {debugger.Count}");
            var mismatches = 0;
            for (var i = 0; i < Math.Min(record.FrameCount, debugger.Count); i++)
            {
                var a = record.Frames[i];
                var b = debugger[i];
                // The recorder stores module file names; the managed engine reports full paths.
                var debuggerModule = Blank(b.Module) == null ? null : Path.GetFileName(b.Module);
                if (Blank(a.Function) != Blank(b.Function) || a.Line != b.Line || !string.Equals(Blank(a.File), Blank(b.File), StringComparison.OrdinalIgnoreCase) || Blank(a.Module) != Blank(debuggerModule))
                {
                    mismatches++;
                    r.Note($"frame {i}: recorded {a.Module}!{a.Function} {a.File}({a.Line}) vs debugger {b}");
                }
            }

            r.Check(mismatches == 0, "AC-18: every function, module, file and line matches the debugger's call stack");
        }

        private static void ExpectChain(ScenarioResult r, CallStackRecord record, params string[] functions)
        {
            var ok = record.FrameCount >= functions.Length && functions.Select((f, i) => Fn(record, i).Contains(f)).All(x => x);
            r.Check(ok, "frames in order: " + string.Join(" <- ", functions));
        }

        private static void NoteFrames(ScenarioResult r, CallStackRecord record)
        {
            foreach (var f in record.Frames)
            {
                r.Note($"#{f.Index} [{f.Language ?? "-"}] {f.Module ?? "-"} ! {f.Function} | {(f.File == null ? "no source" : Path.GetFileName(f.File) + ":" + f.Line)} | userCode={f.UserCode?.ToString() ?? "-"}");
            }

            foreach (var w in record.CaptureWarnings)
            {
                r.Note("warning: " + w);
            }

            r.Note($"captureDurationMs={record.CaptureDurationMs}");
        }

        private static string Fn(CallStackRecord record, int index) => index < record.Frames.Count ? record.Frames[index].Function ?? string.Empty : string.Empty;

        private static string Blank(string value) => string.IsNullOrEmpty(value) ? null : value;

        private static bool SameFile(string a, string b) => a != null && string.Equals(Path.GetFullPath(a), Path.GetFullPath(b), StringComparison.OrdinalIgnoreCase);

        private static int Count(string text, string value) => Regex.Matches(text, Regex.Escape(value)).Count;

        private static bool TryRead(string path, out List<CallStackRecord> records)
        {
            try
            {
                records = RecordingFile.Read(path);
                return true;
            }
            catch (Exception ex)
            {
                Log.Info("  read failed: " + ex.Message);
                records = null;
                return false;
            }
        }

        private static bool TryWait(Func<bool> condition, TimeSpan timeout)
        {
            try
            {
                Wait.Until(condition, timeout, "condition");
                return true;
            }
            catch (TimeoutException)
            {
                return false;
            }
        }

        private static int Marker(string file, string tag)
        {
            var lines = File.ReadAllLines(file);
            for (var i = 0; i < lines.Length; i++)
            {
                if (lines[i].TrimEnd().EndsWith("BREAKPOINT: " + tag, StringComparison.Ordinal))
                {
                    return i + 1;
                }
            }

            throw new InvalidOperationException($"No 'BREAKPOINT: {tag}' marker in {file}.");
        }

        private static char UnusedDriveLetter()
        {
            var used = DriveInfo.GetDrives().Select(d => char.ToUpperInvariant(d.Name[0])).ToList();
            for (var c = 'Z'; c >= 'D'; c--)
            {
                if (!used.Contains(c))
                {
                    return c;
                }
            }

            throw new InvalidOperationException("No unused drive letter.");
        }
    }

    /// <summary>Finds (and closes) File Explorer windows through the Shell.Application automation object.</summary>
    internal static class ExplorerWindows
    {
        public static bool CloseShowing(string folder)
        {
            var shellType = Type.GetTypeFromProgID("Shell.Application");
            dynamic shell = Activator.CreateInstance(shellType);
            var found = false;
            foreach (dynamic window in shell.Windows())
            {
                try
                {
                    string path = window.Document.Folder.Self.Path;
                    if (string.Equals(Path.GetFullPath(path).TrimEnd('\\'), Path.GetFullPath(folder).TrimEnd('\\'), StringComparison.OrdinalIgnoreCase))
                    {
                        found = true;
                        window.Quit();
                    }
                }
                catch (Exception)
                {
                    // Not a folder window.
                }
            }

            return found;
        }
    }
}

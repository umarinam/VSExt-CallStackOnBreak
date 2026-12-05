using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using CallStackRecorder.Capture;
using CallStackRecorder.Models;
using CallStackRecorder.Options;
using CallStackRecorder.Recording;
using EnvDTE;
using EnvDTE80;
using Microsoft.VisualStudio.Shell;

namespace CallStackRecorder.Services
{
    /// <summary>
    /// Connects the commands, the debugger events, the capture service and the recording session.
    /// </summary>
    /// <remarks>
    /// Every public member runs on the Visual Studio UI thread (commands and DTE events are raised there).
    /// No exception escapes to Visual Studio: failures are reported in the Output window pane.
    /// </remarks>
    internal sealed class RecorderController : IDisposable
    {
        private readonly DTE2 _dte;
        private readonly OutputWindowService _output;
        private readonly Func<RecorderOptions> _getOptions;
        private readonly RecordingSessionService _sessions = new RecordingSessionService();
        private readonly DebuggerEventService _debuggerEvents;
        private readonly CallStackCaptureService _capture;

        // Options are copied when recording starts so that one recording is captured consistently.
        private ActiveSettings _settings = new ActiveSettings();

        public RecorderController(DTE2 dte, OutputWindowService output, Func<RecorderOptions> getOptions)
        {
            _dte = dte ?? throw new ArgumentNullException(nameof(dte));
            _output = output ?? throw new ArgumentNullException(nameof(output));
            _getOptions = getOptions ?? throw new ArgumentNullException(nameof(getOptions));
            _debuggerEvents = new DebuggerEventService(dte);
            _capture = new CallStackCaptureService(dte);
            _debuggerEvents.BreakModeEntered += OnBreakModeEntered;
            _debuggerEvents.DebuggingEnded += OnDebuggingEnded;
        }

        public bool IsRecording => _sessions.IsRecording;

        /// <summary>The file being recorded or, after Stop Recording, the last file recorded in this Visual Studio session.</summary>
        public string RecordingFilePath => _sessions.LastSession?.OutputFilePath;

        public void StartRecording()
        {
            ThreadHelper.ThrowIfNotOnUIThread();
            _output.Show();

            var active = _sessions.CurrentSession;
            if (active != null)
            {
                _output.WriteLine("Already recording. Stop the current recording before starting a new one.");
                _output.WriteRaw("Output: " + active.OutputFilePath);
                return;
            }

            RecordingSession session;
            try
            {
                var options = _getOptions();
                var settings = new ActiveSettings
                {
                    Capture = new CaptureSettings { MaxFrames = options.MaxFrames },
                    IncludeNonBreakpointBreaks = options.RecordNonBreakpointBreaks,
                    WriteFrames = options.WriteFramesToOutputWindow,
                };
                var directory = OutputLocation.ResolveDirectory(options.OutputDirectory);
                session = _sessions.Start(directory);
                _settings = settings;
            }
            catch (RecorderException ex)
            {
                _output.WriteLine("Recording not started. " + ex.Message);
                _output.WriteRaw("Check Tools > Options > Call Stack Recorder > General > Output directory.");
                return;
            }

            try
            {
                _debuggerEvents.Subscribe();
            }
            catch (Exception ex) when (!SafeRead.IsCritical(ex))
            {
                _sessions.Stop();
                _output.WriteLine("Recording not started: cannot subscribe to debugger events. " + SafeRead.Describe(ex));
                return;
            }

            _output.WriteLine("Recording started.");
            _output.WriteRaw("Session: " + session.Id.ToString("D"));
            _output.WriteRaw("Output: " + session.OutputFilePath);
            if (_settings.IncludeNonBreakpointBreaks)
            {
                _output.WriteRaw("Steps, exceptions and Break All are recorded as well as breakpoint hits.");
            }

            if (IsInBreakMode())
            {
                _output.WriteRaw("The debugger is already stopped; this break is not recorded. Breakpoints hit after you continue are.");
            }
        }

        public void StopRecording()
        {
            ThreadHelper.ThrowIfNotOnUIThread();
            Stop("Recording stopped.", showWindow: true);
        }

        /// <summary>Called when Visual Studio starts closing: closes the file cleanly.</summary>
        public void OnShutdown()
        {
            ThreadHelper.ThrowIfNotOnUIThread();
            Stop("Recording stopped because Visual Studio is closing.", showWindow: false);
        }

        public void OpenRecordingFile()
        {
            ThreadHelper.ThrowIfNotOnUIThread();
            var path = RecordingFilePath;
            if (path == null)
            {
                _output.Show();
                _output.WriteLine("No recording has been made in this Visual Studio session yet.");
                return;
            }

            if (!File.Exists(path))
            {
                _output.Show();
                _output.WriteLine("The recording file no longer exists: " + path);
                return;
            }

            try
            {
                _dte.ItemOperations.OpenFile(path, Constants.vsViewKindTextView);
            }
            catch (Exception ex) when (!SafeRead.IsCritical(ex))
            {
                _output.Show();
                _output.WriteLine("Cannot open " + path + ". " + SafeRead.Describe(ex));
            }
        }

        public void OpenOutputFolder()
        {
            ThreadHelper.ThrowIfNotOnUIThread();
            try
            {
                var file = RecordingFilePath;
                if (file != null && File.Exists(file))
                {
                    StartExplorer("/select,\"" + file + "\"");
                    return;
                }

                var directory = OutputLocation.ResolveDirectory(_getOptions().OutputDirectory);
                Directory.CreateDirectory(directory);
                StartExplorer("\"" + directory + "\"");
            }
            catch (Exception ex) when (ex is RecorderException || ex is IOException || ex is UnauthorizedAccessException || ex is System.ComponentModel.Win32Exception)
            {
                _output.Show();
                _output.WriteLine("Cannot open the output folder. " + ex.Message);
            }
        }

        /// <summary>Reports a failure that escaped a command, so the user is not left without feedback.</summary>
        public void ReportUnexpectedError(Exception ex)
        {
            _output.WriteLine("Unexpected error: " + SafeRead.Describe(ex));
        }

        /// <summary>Stops listening to the debugger. Must run on the UI thread.</summary>
        public void DetachFromDebugger()
        {
            ThreadHelper.ThrowIfNotOnUIThread();
            _debuggerEvents.Unsubscribe();
        }

        /// <summary>Closes any open recording file. Safe on any thread; call <see cref="DetachFromDebugger"/> first when on the UI thread.</summary>
        public void Dispose()
        {
            _sessions.Dispose();
        }

        private void OnBreakModeEntered(object sender, BreakModeEnteredEventArgs e)
        {
            ThreadHelper.ThrowIfNotOnUIThread();
            if (!_sessions.IsRecording || !BreakReasons.ShouldCapture(e.Reason, _settings.IncludeNonBreakpointBreaks))
            {
                return;
            }

            CallStackRecord record;
            try
            {
                record = _capture.Capture(e.Reason, _settings.Capture);
            }
            catch (Exception ex) when (!SafeRead.IsCritical(ex))
            {
                _output.WriteLine("Break not captured: " + SafeRead.Describe(ex));
                return;
            }

            long hitNumber;
            try
            {
                hitNumber = _sessions.Append(record);
            }
            catch (RecorderException ex)
            {
                _output.WriteLine(ex.Message);
                return;
            }
            catch (InvalidOperationException)
            {
                return; // Recording stopped while capturing.
            }

            _output.WriteLine(DescribeHit(record, hitNumber));
            if (_settings.WriteFrames)
            {
                foreach (var frame in record.Frames)
                {
                    _output.WriteRaw("    " + DescribeFrame(frame));
                }
            }
        }

        private void OnDebuggingEnded(object sender, EventArgs e)
        {
            var session = _sessions.CurrentSession;
            if (session != null)
            {
                _output.WriteLine($"Debugging ended. Still recording ({session.HitCount} {Plural(session.HitCount, "hit")} so far).");
            }
        }

        private void Stop(string message, bool showWindow)
        {
            ThreadHelper.ThrowIfNotOnUIThread();
            try
            {
                _debuggerEvents.Unsubscribe();
            }
            catch (Exception ex) when (!SafeRead.IsCritical(ex))
            {
                Debug.WriteLine("Call Stack Recorder: unsubscribe failed: " + ex);
            }

            var session = _sessions.Stop();
            if (showWindow)
            {
                _output.Show();
            }

            if (session == null)
            {
                if (showWindow)
                {
                    _output.WriteLine("Not recording.");
                }

                return;
            }

            _output.WriteLine(message);
            _output.WriteRaw((_settings.IncludeNonBreakpointBreaks ? "Total breaks recorded: " : "Total breakpoint hits: ") + session.HitCount.ToString(CultureInfo.InvariantCulture));
            if (session.WriteFailures > 0)
            {
                _output.WriteRaw($"Not saved because of write errors: {session.WriteFailures}");
            }

            _output.WriteRaw("Output: " + session.OutputFilePath);
        }

        private bool IsInBreakMode()
        {
            ThreadHelper.ThrowIfNotOnUIThread();
            try
            {
                return _dte.Debugger.CurrentMode == dbgDebugMode.dbgBreakMode;
            }
            catch (Exception ex) when (!SafeRead.IsCritical(ex))
            {
                return false;
            }
        }

        private static void StartExplorer(string arguments)
        {
            using (System.Diagnostics.Process.Start(new ProcessStartInfo("explorer.exe", arguments) { UseShellExecute = true }))
            {
            }
        }

        private static string DescribeHit(CallStackRecord record, long hitNumber)
        {
            var kind = record.BreakReason == BreakReason.Breakpoint ? "Breakpoint" : "Break (" + record.BreakReason + ")";
            var text = $"{kind} #{hitNumber} captured - {record.FrameCount} {Plural(record.FrameCount, "frame")}.";
            var warnings = record.CaptureWarnings.Count;
            return warnings == 0 ? text : text + $" {warnings} capture {Plural(warnings, "warning")} (see captureWarnings in the file).";
        }

        private static string DescribeFrame(StackFrameRecord frame)
        {
            var location = frame.File == null ? string.Empty : $"  {frame.File}({frame.Line?.ToString(CultureInfo.InvariantCulture) ?? "?"})";
            return $"#{frame.Index} {frame.Module ?? "?"}!{frame.Function ?? "?"}{location}";
        }

        private static string Plural(long count, string noun)
        {
            return count == 1 ? noun : noun + "s";
        }

        private sealed class ActiveSettings
        {
            public CaptureSettings Capture { get; set; } = new CaptureSettings();

            public bool IncludeNonBreakpointBreaks { get; set; }

            public bool WriteFrames { get; set; }
        }
    }
}

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using CallStackRecorder.Models;

namespace CallStackRecorder.Capture
{
    /// <summary>Options that affect what is captured for each break.</summary>
    public sealed class CaptureSettings
    {
        /// <summary>Maximum frames per record; 0 captures the whole stack.</summary>
        public int MaxFrames { get; set; }
    }

    /// <summary>
    /// Copies the debugger state at a break into a <see cref="CallStackRecord"/>.
    /// </summary>
    /// <remarks>
    /// Each value is read separately: a value the debugger cannot supply becomes null plus a warning, and the
    /// remaining values and frames are still captured. Values are never inferred, with one documented exception:
    /// a breakpoint that the debugger does not name a function for takes the function of frame 0.
    /// <para>When used with EnvDTE this must run on the UI thread while the debugger is in break mode.</para>
    /// </remarks>
    public static class CallStackRecordBuilder
    {
        /// <summary>Placeholder frame the debugger shows in place of non-user code when Just My Code is on.</summary>
        public const string ExternalCodeFrame = "[External Code]";

        /// <summary>Captures one record. Never throws for debugger failures; see <see cref="CallStackRecord.CaptureWarnings"/>.</summary>
        public static CallStackRecord Build(IBreakContext context, BreakReason reason, DateTime timestampUtc, CaptureSettings settings = null)
        {
            if (context == null)
            {
                throw new ArgumentNullException(nameof(context));
            }

            settings = settings ?? new CaptureSettings();
            var stopwatch = Stopwatch.StartNew();
            var record = new CallStackRecord
            {
                TimestampUtc = DateTime.SpecifyKind(timestampUtc, DateTimeKind.Utc),
                BreakReason = reason,
            };
            var warnings = record.CaptureWarnings;

            record.ProcessId = SafeRead.Get<int?>(() => context.GetProcessId(), "Process ID", warnings);
            record.ProcessName = FileNameOf(SafeRead.Get(() => context.GetProcessName(), "Process name", warnings));
            record.ThreadId = SafeRead.Get<int?>(() => context.GetThreadId(), "Thread ID", warnings);
            record.ThreadName = NullIfBlank(SafeRead.Get(() => context.GetThreadName(), "Thread name", warnings));

            CaptureFrames(context, settings, record);

            if (reason == BreakReason.Breakpoint)
            {
                record.Breakpoint = CaptureBreakpoint(context, record);
            }

            AddSummaryWarnings(record);

            stopwatch.Stop();
            record.CaptureDurationMs = Math.Round(stopwatch.Elapsed.TotalMilliseconds, 3);
            return record;
        }

        private static void CaptureFrames(IBreakContext context, CaptureSettings settings, CallStackRecord record)
        {
            var warnings = record.CaptureWarnings;
            var frames = SafeRead.Get(() => context.GetFrames(), "Call stack", warnings);
            if (frames == null)
            {
                return;
            }

            var enumerator = SafeRead.Get(() => frames.GetEnumerator(), "Call stack", warnings);
            if (enumerator == null)
            {
                return;
            }

            try
            {
                var index = 0;
                while (true)
                {
                    bool hasFrame;
                    try
                    {
                        hasFrame = enumerator.MoveNext();
                    }
                    catch (Exception ex) when (!SafeRead.IsCritical(ex))
                    {
                        warnings.Add($"Call stack enumeration stopped after {index} frame(s): {SafeRead.Describe(ex)}");
                        return;
                    }

                    if (!hasFrame)
                    {
                        return;
                    }

                    if (settings.MaxFrames > 0 && index >= settings.MaxFrames)
                    {
                        warnings.Add($"Call stack truncated to the first {settings.MaxFrames} frames (Maximum frames option).");
                        return;
                    }

                    record.Frames.Add(BuildFrame(index, enumerator.Current, warnings));
                    index++;
                }
            }
            finally
            {
                try
                {
                    enumerator.Dispose();
                }
                catch (Exception ex) when (!SafeRead.IsCritical(ex))
                {
                    // Releasing the debugger's enumerator failed; the frames are already copied.
                }
            }
        }

        private static StackFrameRecord BuildFrame(int index, IStackFrameSource source, List<string> warnings)
        {
            var frame = new StackFrameRecord { Index = index };
            if (source == null)
            {
                warnings.Add($"Frame {index}: the debugger returned an empty frame.");
                return frame;
            }

            var label = "Frame " + index;
            frame.Function = NullIfBlank(SafeRead.Get(source.GetFunctionName, label + " function", warnings));
            frame.Module = ModuleName(SafeRead.Get(source.GetModule, label + " module", warnings));
            frame.Language = NullIfBlank(SafeRead.Get(source.GetLanguage, label + " language", warnings));

            var supportsSource = SafeRead.Get(() => source.SupportsSourceLocation, label + " source location", warnings);
            if (supportsSource)
            {
                // For frames without line information (no symbols, system code, transition frames) EnvDTE throws
                // E_FAIL instead of returning an empty value. That is the normal "unknown" answer, so it becomes
                // null and is counted in the summary warning rather than producing a warning per frame.
                frame.File = NullIfBlank(SafeRead.GetOrDefault(source.GetFileName));
                frame.Line = PositiveOrNull(SafeRead.GetOrDefault<uint?>(() => source.GetLineNumber()));
                frame.UserCode = SafeRead.Get<bool?>(() => source.GetIsUserCode(), label + " user-code flag", warnings);
            }

            return frame;
        }

        private static BreakpointInfo CaptureBreakpoint(IBreakContext context, CallStackRecord record)
        {
            var warnings = record.CaptureWarnings;
            var source = SafeRead.Get(() => context.GetBreakpointLastHit(), "Breakpoint last hit", warnings);
            if (source == null)
            {
                warnings.Add("The debugger did not report which breakpoint was hit.");
                return null;
            }

            var info = new BreakpointInfo
            {
                Function = NullIfBlank(SafeRead.Get(source.GetFunctionName, "Breakpoint function", warnings)),
                File = NullIfBlank(SafeRead.Get(source.GetFile, "Breakpoint file", warnings)),
                Line = PositiveOrNull(SafeRead.Get<int?>(() => source.GetFileLine(), "Breakpoint line", warnings)),
                HitCount = PositiveOrNull(SafeRead.Get<int?>(() => source.GetCurrentHits(), "Breakpoint hit count", warnings)),
            };

            var top = record.Frames.Count > 0 ? record.Frames[0] : null;
            if (info.Function == null && top != null)
            {
                info.Function = top.Function;
            }

            // BreakpointLastHit is not cleared by breaks that are not real breakpoints (for example a hard-coded
            // __debugbreak() or Debugger.Break(), which the debugger also reports as a breakpoint). A file that
            // does not match the frame where execution stopped means the value is probably stale.
            if (info.File != null && top?.File != null && !SameFileName(info.File, top.File))
            {
                warnings.Add(
                    $"The breakpoint reported by the debugger ({info.File}:{info.Line}) is not in the current frame " +
                    $"({top.File}:{top.Line}); it may be stale, for example after a hard-coded break such as __debugbreak() or Debugger.Break().");
            }

            return info;
        }

        private static void AddSummaryWarnings(CallStackRecord record)
        {
            var frames = record.Frames;
            if (frames.Count == 0)
            {
                record.CaptureWarnings.Add("No stack frames were captured.");
                return;
            }

            var externalCode = frames.Count(f => f.Function == ExternalCodeFrame);
            if (externalCode > 0)
            {
                record.CaptureWarnings.Add(
                    $"{externalCode} frame(s) are collapsed \"{ExternalCodeFrame}\" placeholders. To capture those frames, " +
                    "turn off Just My Code (Tools > Options > Debugging > General > Enable Just My Code).");
            }

            // Bracketed pseudo-frames ("[External Code]", "[Native to Managed Transition]", ...) never have a source location.
            var withoutSource = frames.Count(f => (f.File == null || f.Line == null) && !IsAnnotationFrame(f));
            if (withoutSource > 0)
            {
                record.CaptureWarnings.Add(
                    $"{withoutSource} of {frames.Count} frame(s) have no source location (symbols not loaded, or system or external code).");
            }
        }

        private static bool IsAnnotationFrame(StackFrameRecord frame)
        {
            var name = frame.Function;
            return name != null && name.Length > 1 && name[0] == '[' && name[name.Length - 1] == ']';
        }

        private static bool SameFileName(string a, string b)
        {
            try
            {
                return string.Equals(Path.GetFileName(a), Path.GetFileName(b), StringComparison.OrdinalIgnoreCase);
            }
            catch (ArgumentException)
            {
                return string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
            }
        }

        // The managed-only debug engine reports the module's full path, the native and mixed engines only its
        // file name. Recording the file name keeps the field consistent across engines.
        private static string ModuleName(string module)
        {
            module = NullIfBlank(module);
            if (module == null || module.IndexOfAny(new[] { '\\', '/' }) < 0)
            {
                return module;
            }

            try
            {
                return NullIfBlank(Path.GetFileName(module)) ?? module;
            }
            catch (ArgumentException)
            {
                return module;
            }
        }

        private static string FileNameOf(string processName)
        {
            processName = NullIfBlank(processName);
            if (processName == null)
            {
                return null;
            }

            try
            {
                return Path.GetFileName(processName);
            }
            catch (ArgumentException)
            {
                return processName;
            }
        }

        private static string NullIfBlank(string value)
        {
            return string.IsNullOrWhiteSpace(value) ? null : value;
        }

        private static int? PositiveOrNull(uint? value)
        {
            return value > 0 && value <= int.MaxValue ? (int?)value.Value : null;
        }

        private static int? PositiveOrNull(int? value)
        {
            return value > 0 ? value : null;
        }
    }
}

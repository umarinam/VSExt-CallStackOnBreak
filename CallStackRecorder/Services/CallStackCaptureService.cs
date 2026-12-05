using System;
using CallStackRecorder.Capture;
using CallStackRecorder.Models;
using EnvDTE80;
using Microsoft.VisualStudio.Shell;

namespace CallStackRecorder.Services
{
    /// <summary>Captures the call stack of the thread that broke, as plain data.</summary>
    /// <remarks>
    /// Reads only what the Call Stack window shows: no expressions are evaluated, no locals are read, no other
    /// thread is inspected and no breakpoint is changed.
    /// </remarks>
    internal sealed class CallStackCaptureService
    {
        private readonly DTE2 _dte;

        public CallStackCaptureService(DTE2 dte)
        {
            _dte = dte ?? throw new ArgumentNullException(nameof(dte));
        }

        /// <summary>
        /// Builds a record for the current break. Must be called on the UI thread from the break-mode event,
        /// while the debuggee is stopped. Debugger failures become warnings in the record.
        /// </summary>
        public CallStackRecord Capture(BreakReason reason, CaptureSettings settings)
        {
            ThreadHelper.ThrowIfNotOnUIThread();

            // Taken first, so the timestamp is the moment the break was reported rather than the end of the capture.
            var timestampUtc = DateTime.UtcNow;
            var context = new DteBreakContext(_dte.Debugger);
            return CallStackRecordBuilder.Build(context, reason, timestampUtc, settings);
        }
    }
}

using System;
using System.Collections.Generic;
using CallStackRecorder.Capture;
using EnvDTE;
using EnvDTE90a;
using Microsoft.VisualStudio.Shell;

namespace CallStackRecorder.Services
{
    // Adapters from EnvDTE to the Core capture interfaces.
    //
    // Threading: EnvDTE objects are COM objects that belong to the Visual Studio UI thread. Every member below
    // checks that it runs there. They are only used inside CallStackCaptureService.Capture, synchronously, while
    // the debugger is in break mode; the adapters (and the COM objects they wrap) are dropped as soon as the
    // record has been built, so no COM stack frame outlives the break.
    //
    // Members throw whatever EnvDTE throws (usually COMException); CallStackRecordBuilder records the failure as a
    // warning and carries on with the next value.

    /// <summary><see cref="IBreakContext"/> over <c>DTE.Debugger</c>.</summary>
    internal sealed class DteBreakContext : IBreakContext
    {
        private readonly Debugger _debugger;
        private EnvDTE.Process _process;
        private EnvDTE.Thread _thread;

        public DteBreakContext(Debugger debugger)
        {
            _debugger = debugger ?? throw new ArgumentNullException(nameof(debugger));
        }

        private EnvDTE.Process CurrentProcess
        {
            get
            {
                ThreadHelper.ThrowIfNotOnUIThread();
                return _process ?? (_process = _debugger.CurrentProcess
                    ?? throw new InvalidOperationException("the debugger reports no current process"));
            }
        }

        private EnvDTE.Thread CurrentThread
        {
            get
            {
                ThreadHelper.ThrowIfNotOnUIThread();
                return _thread ?? (_thread = _debugger.CurrentThread
                    ?? throw new InvalidOperationException("the debugger reports no current thread"));
            }
        }

        public int GetProcessId()
        {
            ThreadHelper.ThrowIfNotOnUIThread();
            return CurrentProcess.ProcessID;
        }

        public string GetProcessName()
        {
            ThreadHelper.ThrowIfNotOnUIThread();
            return CurrentProcess.Name;
        }

        public int GetThreadId()
        {
            ThreadHelper.ThrowIfNotOnUIThread();
            return CurrentThread.ID;
        }

        public string GetThreadName()
        {
            ThreadHelper.ThrowIfNotOnUIThread();
            return CurrentThread.Name;
        }

        public IEnumerable<IStackFrameSource> GetFrames()
        {
            ThreadHelper.ThrowIfNotOnUIThread();
            return Enumerate(CurrentThread.StackFrames);
        }

        public IBreakpointSource GetBreakpointLastHit()
        {
            ThreadHelper.ThrowIfNotOnUIThread();
            var breakpoint = _debugger.BreakpointLastHit;
            return breakpoint == null ? null : new DteBreakpointSource(breakpoint);
        }

        // Lazy so that a failure part-way through the stack still leaves the frames read before it.
        private static IEnumerable<IStackFrameSource> Enumerate(StackFrames frames)
        {
            ThreadHelper.ThrowIfNotOnUIThread();
            if (frames == null)
            {
                yield break;
            }

            foreach (StackFrame frame in frames)
            {
                yield return new DteStackFrameSource(frame);
            }
        }
    }

    /// <summary><see cref="IStackFrameSource"/> over <c>EnvDTE.StackFrame</c> / <c>EnvDTE90a.StackFrame2</c>.</summary>
    internal sealed class DteStackFrameSource : IStackFrameSource
    {
        private readonly StackFrame _frame;

        // StackFrame2 (Visual Studio 2008 and later) adds the source file, line and user-code flag.
        private readonly StackFrame2 _frame2;

        public DteStackFrameSource(StackFrame frame)
        {
            ThreadHelper.ThrowIfNotOnUIThread();
            _frame = frame;
            _frame2 = frame as StackFrame2;
        }

        public bool SupportsSourceLocation => _frame2 != null;

        public string GetFunctionName()
        {
            ThreadHelper.ThrowIfNotOnUIThread();
            return _frame.FunctionName;
        }

        public string GetModule()
        {
            ThreadHelper.ThrowIfNotOnUIThread();
            return _frame.Module;
        }

        public string GetLanguage()
        {
            ThreadHelper.ThrowIfNotOnUIThread();
            return _frame.Language;
        }

        public string GetFileName()
        {
            ThreadHelper.ThrowIfNotOnUIThread();
            return _frame2.FileName;
        }

        public uint GetLineNumber()
        {
            ThreadHelper.ThrowIfNotOnUIThread();
            return _frame2.LineNumber;
        }

        public bool GetIsUserCode()
        {
            ThreadHelper.ThrowIfNotOnUIThread();
            return _frame2.UserCode;
        }
    }

    /// <summary><see cref="IBreakpointSource"/> over <c>EnvDTE.Breakpoint</c>.</summary>
    internal sealed class DteBreakpointSource : IBreakpointSource
    {
        private readonly Breakpoint _breakpoint;

        public DteBreakpointSource(Breakpoint breakpoint)
        {
            _breakpoint = breakpoint;
        }

        public string GetFunctionName()
        {
            ThreadHelper.ThrowIfNotOnUIThread();
            return _breakpoint.FunctionName;
        }

        public string GetFile()
        {
            ThreadHelper.ThrowIfNotOnUIThread();
            return _breakpoint.File;
        }

        public int GetFileLine()
        {
            ThreadHelper.ThrowIfNotOnUIThread();
            return _breakpoint.FileLine;
        }

        public int GetCurrentHits()
        {
            ThreadHelper.ThrowIfNotOnUIThread();
            return _breakpoint.CurrentHits;
        }
    }
}

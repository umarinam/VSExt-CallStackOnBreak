using System;
using System.Diagnostics;
using CallStackRecorder.Capture;
using CallStackRecorder.Models;
using EnvDTE;
using EnvDTE80;
using Microsoft.VisualStudio.Shell;

namespace CallStackRecorder.Services
{
    /// <summary>Arguments of <see cref="DebuggerEventService.BreakModeEntered"/>.</summary>
    internal sealed class BreakModeEnteredEventArgs : EventArgs
    {
        public BreakModeEnteredEventArgs(BreakReason reason)
        {
            Reason = reason;
        }

        public BreakReason Reason { get; }
    }

    /// <summary>Subscribes to the debugger's break-mode and design-mode events through EnvDTE.</summary>
    /// <remarks>
    /// Visual Studio raises these events on the UI thread. The handlers never change the execution action,
    /// so the debugger stays in break mode exactly as it would without the extension.
    /// </remarks>
    internal sealed class DebuggerEventService
    {
        private readonly DTE2 _dte;

        // DTE event sources are COM wrappers. If nothing keeps a reference to the wrapper, the garbage collector
        // releases it and the handlers silently stop being called, so it is held for as long as we are subscribed.
        private DebuggerEvents _debuggerEvents;

        public DebuggerEventService(DTE2 dte)
        {
            _dte = dte ?? throw new ArgumentNullException(nameof(dte));
        }

        /// <summary>Raised when the debugger enters break mode, for any reason.</summary>
        public event EventHandler<BreakModeEnteredEventArgs> BreakModeEntered;

        /// <summary>Raised when debugging ends (the debugger returns to design mode).</summary>
        public event EventHandler DebuggingEnded;

        public bool IsSubscribed => _debuggerEvents != null;

        public void Subscribe()
        {
            ThreadHelper.ThrowIfNotOnUIThread();
            if (_debuggerEvents != null)
            {
                return;
            }

            var events = _dte.Events.DebuggerEvents;
            events.OnEnterBreakMode += OnEnterBreakMode;
            events.OnEnterDesignMode += OnEnterDesignMode;
            _debuggerEvents = events;
        }

        public void Unsubscribe()
        {
            ThreadHelper.ThrowIfNotOnUIThread();
            var events = _debuggerEvents;
            if (events == null)
            {
                return;
            }

            _debuggerEvents = null;
            events.OnEnterBreakMode -= OnEnterBreakMode;
            events.OnEnterDesignMode -= OnEnterDesignMode;
        }

        private void OnEnterBreakMode(dbgEventReason reason, ref dbgExecutionAction executionAction)
        {
            ThreadHelper.ThrowIfNotOnUIThread();

            // executionAction is deliberately left as dbgExecutionActionDefault: the extension never resumes,
            // steps or stops the debuggee.
            Raise(BreakModeEntered, new BreakModeEnteredEventArgs(BreakReasons.FromDteEventReason((int)reason)));
        }

        private void OnEnterDesignMode(dbgEventReason reason)
        {
            ThreadHelper.ThrowIfNotOnUIThread();
            Raise(DebuggingEnded, EventArgs.Empty);
        }

        private void Raise<T>(EventHandler<T> handler, T args)
        {
            try
            {
                handler?.Invoke(this, args);
            }
            catch (Exception ex) when (!SafeRead.IsCritical(ex))
            {
                // An exception must never travel back into the debugger's event source.
                Debug.WriteLine("Call Stack Recorder: debugger event handler failed: " + ex);
            }
        }

        private void Raise(EventHandler handler, EventArgs args)
        {
            try
            {
                handler?.Invoke(this, args);
            }
            catch (Exception ex) when (!SafeRead.IsCritical(ex))
            {
                Debug.WriteLine("Call Stack Recorder: debugger event handler failed: " + ex);
            }
        }
    }
}

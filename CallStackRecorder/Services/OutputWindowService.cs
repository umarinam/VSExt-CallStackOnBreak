using System;
using System.Globalization;
using Microsoft.VisualStudio;
using Microsoft.VisualStudio.Shell;
using Microsoft.VisualStudio.Shell.Interop;

namespace CallStackRecorder.Services
{
    /// <summary>Writes status messages to the "Call Stack Recorder" pane of the Output window.</summary>
    internal sealed class OutputWindowService
    {
        public const string PaneTitle = "Call Stack Recorder";

        private readonly IVsOutputWindowPane _pane;
        private readonly IVsUIShell _shell;

        private OutputWindowService(IVsOutputWindowPane pane, IVsUIShell shell)
        {
            _pane = pane;
            _shell = shell;
        }

        /// <summary>Finds or creates the pane. Must be called on the UI thread.</summary>
        public static OutputWindowService Create(IVsOutputWindow outputWindow, IVsUIShell shell)
        {
            ThreadHelper.ThrowIfNotOnUIThread();
            var paneGuid = PackageGuids.OutputPane;
            if (ErrorHandler.Failed(outputWindow.GetPane(ref paneGuid, out var pane)) || pane == null)
            {
                ErrorHandler.ThrowOnFailure(outputWindow.CreatePane(ref paneGuid, PaneTitle, fInitVisible: 1, fClearWithSolution: 0));
                ErrorHandler.ThrowOnFailure(outputWindow.GetPane(ref paneGuid, out pane));
            }

            return new OutputWindowService(pane, shell);
        }

        /// <summary>Writes "[HH:mm:ss.fff] message". Safe to call from any thread.</summary>
        public void WriteLine(string message)
        {
            WriteRaw("[" + DateTime.Now.ToString("HH:mm:ss.fff", CultureInfo.InvariantCulture) + "] " + message);
        }

        /// <summary>Writes a line without a timestamp. Safe to call from any thread.</summary>
        public void WriteRaw(string text)
        {
#pragma warning disable VSTHRD010 // OutputStringThreadSafe is the one IVsOutputWindowPane method documented as callable from any thread.
            _pane?.OutputStringThreadSafe(text + Environment.NewLine);
#pragma warning restore VSTHRD010
        }

        /// <summary>Shows the Output window with this pane selected, without taking keyboard focus.</summary>
        public void Show()
        {
            ThreadHelper.ThrowIfNotOnUIThread();
            var outputWindowGuid = new Guid(ToolWindowGuids80.Outputwindow);
            if (_shell != null
                && ErrorHandler.Succeeded(_shell.FindToolWindow((uint)__VSFINDTOOLWIN.FTW_fForceCreate, ref outputWindowGuid, out var frame))
                && frame != null)
            {
                frame.ShowNoActivate();
            }

            _pane?.Activate();
        }
    }
}

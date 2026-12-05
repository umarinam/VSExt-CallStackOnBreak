using System;
using System.ComponentModel.Design;
using System.Runtime.InteropServices;
using System.Threading;
using CallStackRecorder.Commands;
using CallStackRecorder.Options;
using CallStackRecorder.Services;
using EnvDTE;
using EnvDTE80;
using Microsoft;
using Microsoft.VisualStudio.Shell;
using Microsoft.VisualStudio.Shell.Interop;
using Task = System.Threading.Tasks.Task;

namespace CallStackRecorder
{
    /// <summary>
    /// Call Stack Recorder package. It loads on first use of one of its commands (or its options page) and only
    /// wires services together; the work is done by <see cref="RecorderController"/> and the Core library.
    /// </summary>
    [PackageRegistration(UseManagedResourcesOnly = true, AllowsBackgroundLoading = true)]
    [ProvideMenuResource("Menus.ctmenu", 1)]
    [ProvideOptionPage(typeof(RecorderOptions), "Call Stack Recorder", "General", 0, 0, true)]
    [ProvideBindingPath] // Lets Visual Studio find CallStackRecorder.Core.dll next to this assembly.
    [Guid(PackageGuids.PackageString)]
    public sealed class CallStackRecorderPackage : AsyncPackage
    {
        private RecorderController _controller;

        // Held so the COM event source is not garbage collected while subscribed.
        private DTEEvents _dteEvents;

        protected override async Task InitializeAsync(CancellationToken cancellationToken, IProgress<ServiceProgressData> progress)
        {
            // EnvDTE, the Output window and menu commands all belong to the UI thread.
            await JoinableTaskFactory.SwitchToMainThreadAsync(cancellationToken);

            var dte = await GetServiceAsync(typeof(DTE)) as DTE2;
            var outputWindow = await GetServiceAsync(typeof(SVsOutputWindow)) as IVsOutputWindow;
            var shell = await GetServiceAsync(typeof(SVsUIShell)) as IVsUIShell;
            var commandService = await GetServiceAsync(typeof(IMenuCommandService)) as OleMenuCommandService;
            Assumes.Present(dte);
            Assumes.Present(outputWindow);
            Assumes.Present(commandService);

            var output = OutputWindowService.Create(outputWindow, shell);
            _controller = new RecorderController(dte, output, () => (RecorderOptions)GetDialogPage(typeof(RecorderOptions)));

            StartRecordingCommand.Register(commandService, _controller);
            StopRecordingCommand.Register(commandService, _controller);
            OpenRecordingFileCommand.Register(commandService, _controller);
            OpenOutputFolderCommand.Register(commandService, _controller);

            _dteEvents = dte.Events.DTEEvents;
            _dteEvents.OnBeginShutdown += OnBeginShutdown;
        }

        protected override void Dispose(bool disposing)
        {
            var controller = _controller;
            if (disposing && controller != null)
            {
                _controller = null;

                // Visual Studio normally disposes packages on the UI thread. If it does not, the event
                // subscription is left to die with the process and only the recording file is closed.
                if (ThreadHelper.CheckAccess())
                {
#pragma warning disable VSTHRD010 // Guarded by ThreadHelper.CheckAccess above.
                    controller.DetachFromDebugger();
#pragma warning restore VSTHRD010
                }

                controller.Dispose();
            }

            base.Dispose(disposing);
        }

        private void OnBeginShutdown()
        {
            ThreadHelper.ThrowIfNotOnUIThread();
            try
            {
                _controller?.OnShutdown();
            }
            catch (Exception ex) when (!Capture.SafeRead.IsCritical(ex))
            {
                System.Diagnostics.Debug.WriteLine("Call Stack Recorder: shutdown failed: " + ex);
            }

            if (_dteEvents != null)
            {
                _dteEvents.OnBeginShutdown -= OnBeginShutdown;
                _dteEvents = null;
            }
        }
    }
}

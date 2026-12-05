using System;
using System.ComponentModel.Design;
using System.Diagnostics;
using CallStackRecorder.Capture;
using Microsoft.VisualStudio.Shell;

namespace CallStackRecorder.Commands
{
    /// <summary>Registers a menu command whose handler can never throw into Visual Studio.</summary>
    internal static class CommandRegistration
    {
        public static void Add(OleMenuCommandService commandService, int commandId, Action execute, Func<bool> isEnabled, Action<Exception> reportError)
        {
            ThreadHelper.ThrowIfNotOnUIThread();

            var command = new OleMenuCommand(
                (sender, e) =>
                {
                    ThreadHelper.ThrowIfNotOnUIThread();
                    try
                    {
                        execute();
                    }
                    catch (Exception ex) when (!SafeRead.IsCritical(ex))
                    {
                        Debug.WriteLine($"Call Stack Recorder: command 0x{commandId:X4} failed: {ex}");
                        try
                        {
                            reportError(ex);
                        }
                        catch (Exception reportFailure) when (!SafeRead.IsCritical(reportFailure))
                        {
                            Debug.WriteLine("Call Stack Recorder: could not report the failure: " + reportFailure);
                        }
                    }
                },
                new CommandID(PackageGuids.CommandSet, commandId));

            command.BeforeQueryStatus += (sender, e) =>
            {
                ThreadHelper.ThrowIfNotOnUIThread();
                if (sender is OleMenuCommand menuCommand)
                {
                    menuCommand.Enabled = isEnabled();
                }
            };

            commandService.AddCommand(command);
        }
    }
}

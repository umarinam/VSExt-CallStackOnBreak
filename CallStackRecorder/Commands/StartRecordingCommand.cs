using CallStackRecorder.Services;
using Microsoft.VisualStudio.Shell;

namespace CallStackRecorder.Commands
{
    /// <summary>Tools > Call Stack Recorder > Start Recording. Enabled while not recording.</summary>
    internal static class StartRecordingCommand
    {
        public const int CommandId = PackageIds.StartRecording;

        public static void Register(OleMenuCommandService commandService, RecorderController controller)
        {
            ThreadHelper.ThrowIfNotOnUIThread();
            CommandRegistration.Add(commandService, CommandId, controller.StartRecording, () => !controller.IsRecording, controller.ReportUnexpectedError);
        }
    }
}

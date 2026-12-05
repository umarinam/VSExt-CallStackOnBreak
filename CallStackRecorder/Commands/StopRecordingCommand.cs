using CallStackRecorder.Services;
using Microsoft.VisualStudio.Shell;

namespace CallStackRecorder.Commands
{
    /// <summary>Tools > Call Stack Recorder > Stop Recording. Enabled while recording. Does not affect the debug session.</summary>
    internal static class StopRecordingCommand
    {
        public const int CommandId = PackageIds.StopRecording;

        public static void Register(OleMenuCommandService commandService, RecorderController controller)
        {
            ThreadHelper.ThrowIfNotOnUIThread();
            CommandRegistration.Add(commandService, CommandId, controller.StopRecording, () => controller.IsRecording, controller.ReportUnexpectedError);
        }
    }
}

using CallStackRecorder.Services;
using Microsoft.VisualStudio.Shell;

namespace CallStackRecorder.Commands
{
    /// <summary>
    /// Tools > Call Stack Recorder > Open Current Recording File: opens the active (or last) recording in the editor.
    /// </summary>
    internal static class OpenRecordingFileCommand
    {
        public const int CommandId = PackageIds.OpenRecordingFile;

        public static void Register(OleMenuCommandService commandService, RecorderController controller)
        {
            ThreadHelper.ThrowIfNotOnUIThread();
            CommandRegistration.Add(commandService, CommandId, controller.OpenRecordingFile, () => controller.RecordingFilePath != null, controller.ReportUnexpectedError);
        }
    }
}

using CallStackRecorder.Services;
using Microsoft.VisualStudio.Shell;

namespace CallStackRecorder.Commands
{
    /// <summary>
    /// Tools > Call Stack Recorder > Open Output Folder: opens File Explorer on the output folder,
    /// with the current recording file selected when there is one.
    /// </summary>
    internal static class OpenOutputFolderCommand
    {
        public const int CommandId = PackageIds.OpenOutputFolder;

        public static void Register(OleMenuCommandService commandService, RecorderController controller)
        {
            ThreadHelper.ThrowIfNotOnUIThread();
            CommandRegistration.Add(commandService, CommandId, controller.OpenOutputFolder, () => true, controller.ReportUnexpectedError);
        }
    }
}

using System;

namespace CallStackRecorder
{
    /// <summary>GUIDs shared by the package, the .vsct command table and the Output window pane.</summary>
    /// <remarks>Keep in sync with the GuidSymbol entries in CallStackRecorderPackage.vsct.</remarks>
    internal static class PackageGuids
    {
        public const string PackageString = "0b896f89-5661-45e5-bc0f-697915d40198";
        public const string CommandSetString = "3bdc8338-b680-4c80-852a-a9e72045ffc0";
        public const string OutputPaneString = "8b280e20-1402-4899-b624-a35d7606dfc4";
        public const string OptionsPageString = "0d5ad62b-dcb2-45e7-8ad6-3d5aee21e45a";

        public static readonly Guid CommandSet = new Guid(CommandSetString);
        public static readonly Guid OutputPane = new Guid(OutputPaneString);
    }

    /// <summary>Command IDs. Keep in sync with the IDSymbol entries in CallStackRecorderPackage.vsct.</summary>
    internal static class PackageIds
    {
        public const int StartRecording = 0x0100;
        public const int StopRecording = 0x0101;
        public const int OpenRecordingFile = 0x0102;
        public const int OpenOutputFolder = 0x0103;
    }
}

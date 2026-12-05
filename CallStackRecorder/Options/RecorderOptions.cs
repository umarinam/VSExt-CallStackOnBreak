using System;
using System.ComponentModel;
using System.Runtime.InteropServices;
using CallStackRecorder.Recording;
using Microsoft.VisualStudio.Shell;

namespace CallStackRecorder.Options
{
    /// <summary>Tools > Options > Call Stack Recorder > General.</summary>
    /// <remarks>
    /// Read when recording starts; changes apply to the next recording. Also available to automation as
    /// DTE.Properties["Call Stack Recorder", "General"].
    /// </remarks>
    [ComVisible(true)]
    [Guid(PackageGuids.OptionsPageString)]
    public sealed class RecorderOptions : DialogPage
    {
        private int _maxFrames;

        [Category("Output")]
        [DisplayName("Output directory")]
        [Description("Folder for recording files. Environment variables such as %LOCALAPPDATA% are expanded. Leave empty to use " + OutputLocation.DefaultDirectory + ".")]
        [DefaultValue(OutputLocation.DefaultDirectory)]
        public string OutputDirectory { get; set; } = OutputLocation.DefaultDirectory;

        [Category("Output")]
        [DisplayName("Write frames to the Output window")]
        [Description("Also print every captured frame to the Call Stack Recorder pane. Off by default; the frames are always in the recording file.")]
        [DefaultValue(false)]
        public bool WriteFramesToOutputWindow { get; set; }

        [Category("Capture")]
        [DisplayName("Record non-breakpoint breaks")]
        [Description("Also record breaks caused by Step Into/Over/Out, exceptions and Break All. Off by default: only breakpoint hits are recorded.")]
        [DefaultValue(false)]
        public bool RecordNonBreakpointBreaks { get; set; }

        [Category("Capture")]
        [DisplayName("Maximum frames per record")]
        [Description("0 records the whole call stack. A positive number keeps only that many frames, starting from the function that broke.")]
        [DefaultValue(0)]
        public int MaxFrames
        {
            get => _maxFrames;
            set => _maxFrames = Math.Max(0, value);
        }
    }
}

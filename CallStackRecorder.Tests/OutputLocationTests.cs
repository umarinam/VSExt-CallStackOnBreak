using System;
using System.IO;
using CallStackRecorder.Recording;
using NUnit.Framework;

namespace CallStackRecorder.Tests
{
    [TestFixture]
    public class OutputLocationTests
    {
        [TestCase(null)]
        [TestCase("")]
        [TestCase("   ")]
        public void ResolveDirectory_BlankMeansDefault(string configured)
        {
            var expected = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "CallStackRecorder", "Sessions");

            Assert.That(OutputLocation.ResolveDirectory(configured), Is.EqualTo(expected).IgnoreCase);
        }

        [Test]
        public void ResolveDirectory_DefaultSettingIsUnderLocalAppData()
        {
            var expected = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "CallStackRecorder", "Sessions");

            Assert.That(OutputLocation.ResolveDirectory(OutputLocation.DefaultDirectory), Is.EqualTo(expected).IgnoreCase);
        }

        [Test]
        public void ResolveDirectory_ExpandsEnvironmentVariables()
        {
            var resolved = OutputLocation.ResolveDirectory(@"%TEMP%\Recordings");

            Assert.That(resolved, Is.EqualTo(Path.GetFullPath(Path.Combine(Path.GetTempPath(), "Recordings"))).IgnoreCase);
        }

        [TestCase(@"C:\Recordings")]
        [TestCase(@"C:/Recordings/Today")]
        [TestCase(@"\\server\share\Recordings")]
        public void ResolveDirectory_AcceptsAbsolutePaths(string configured)
        {
            Assert.That(() => OutputLocation.ResolveDirectory(configured), Throws.Nothing);
        }

        [TestCase("Recordings")]
        [TestCase(@".\Recordings")]
        [TestCase(@"\Recordings")]
        [TestCase(@"C:Recordings")]
        public void ResolveDirectory_RejectsRelativePaths(string configured)
        {
            var ex = Assert.Throws<RecorderException>(() => OutputLocation.ResolveDirectory(configured));
            Assert.That(ex.Message, Does.Contain("absolute"));
        }

        [TestCase(@"C:\bad|name")]
        [TestCase(@"C:\bad<name>")]
        [TestCase("C:\\bad\"name")]
        [TestCase(@"C:\a:b")]
        public void ResolveDirectory_RejectsInvalidCharacters(string configured)
        {
            Assert.Throws<RecorderException>(() => OutputLocation.ResolveDirectory(configured));
        }

        [Test]
        public void ResolveDirectory_RejectsUndefinedEnvironmentVariables()
        {
            var ex = Assert.Throws<RecorderException>(() => OutputLocation.ResolveDirectory(@"%CALLSTACKRECORDER_NOT_DEFINED_42%\x"));
            Assert.That(ex.Message, Does.Contain("not defined"));
        }

        [Test]
        public void BaseFileName_FollowsSpecifiedPattern()
        {
            var name = OutputLocation.BaseFileName(new DateTime(2026, 12, 6, 10, 55, 30));

            Assert.That(name + OutputLocation.FileExtension, Is.EqualTo("CallStacks_20261206_105530.jsonl"));
        }
    }
}

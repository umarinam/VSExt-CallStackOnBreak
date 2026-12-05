using System;
using System.IO;
using System.Linq;
using System.Text;
using CallStackRecorder.Recording;
using CallStackRecorder.Serialization;
using NUnit.Framework;

namespace CallStackRecorder.Tests
{
    [TestFixture]
    public class JsonLineWriterTests
    {
        private TempDirectory _temp;

        [SetUp]
        public void SetUp() => _temp = new TempDirectory();

        [TearDown]
        public void TearDown() => _temp.Dispose();

        [Test]
        public void CreateNew_CreatesMissingFolderAndJsonlFile()
        {
            var folder = Path.Combine(_temp.Path, "a", "b");

            using (var writer = JsonLineWriter.CreateNew(folder, "CallStacks_20261206_105530"))
            {
                Assert.That(writer.FilePath, Is.EqualTo(Path.Combine(folder, "CallStacks_20261206_105530.jsonl")));
                Assert.That(File.Exists(writer.FilePath));
            }
        }

        [Test]
        public void CreateNew_NeverReusesAnExistingFile()
        {
            var existing = Path.Combine(_temp.Path, "CallStacks_20261206_105530.jsonl");
            File.WriteAllText(existing, "keep me\n");

            using (var second = JsonLineWriter.CreateNew(_temp.Path, "CallStacks_20261206_105530"))
            using (var third = JsonLineWriter.CreateNew(_temp.Path, "CallStacks_20261206_105530"))
            {
                Assert.That(Path.GetFileName(second.FilePath), Is.EqualTo("CallStacks_20261206_105530_2.jsonl"));
                Assert.That(Path.GetFileName(third.FilePath), Is.EqualTo("CallStacks_20261206_105530_3.jsonl"));
            }

            Assert.That(File.ReadAllText(existing), Is.EqualTo("keep me\n"));
        }

        [Test]
        public void Write_AppendsOneLfTerminatedUtf8LinePerRecord()
        {
            string path;
            using (var writer = JsonLineWriter.CreateNew(_temp.Path, "test"))
            {
                path = writer.FilePath;
                for (var i = 1; i <= 3; i++)
                {
                    var record = TestRecords.SpecExample();
                    record.HitNumber = i;
                    record.Frames[0].Function = "Ünïcødé_" + i;
                    writer.Write(record);
                }

                Assert.That(writer.RecordsWritten, Is.EqualTo(3));
            }

            var bytes = File.ReadAllBytes(path);
            Assert.That(bytes.Take(3), Is.Not.EqualTo(new byte[] { 0xEF, 0xBB, 0xBF }), "no byte order mark");
            var text = new UTF8Encoding(false, throwOnInvalidBytes: true).GetString(bytes);
            Assert.That(text, Does.Not.Contain("\r"));
            Assert.That(text, Does.EndWith("\n"));

            var lines = text.TrimEnd('\n').Split('\n');
            Assert.That(lines, Has.Length.EqualTo(3));
            for (var i = 0; i < 3; i++)
            {
                var record = RecordSerializer.Deserialize(lines[i]);
                Assert.That(record.HitNumber, Is.EqualTo(i + 1));
                Assert.That(record.Frames[0].Function, Is.EqualTo("Ünïcødé_" + (i + 1)));
            }
        }

        [Test]
        public void Write_FlushesEachRecordSoItSurvivesACrash()
        {
            var writer = JsonLineWriter.CreateNew(_temp.Path, "crash");
            try
            {
                writer.Write(TestRecords.SpecExample());
                writer.Write(TestRecords.SpecExample());

                // The writer has not been disposed: this is what a crash leaves behind.
                using (var reader = new StreamReader(new FileStream(writer.FilePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite)))
                {
                    var lines = reader.ReadToEnd().Split(new[] { '\n' }, StringSplitOptions.RemoveEmptyEntries);
                    Assert.That(lines, Has.Length.EqualTo(2));
                    Assert.That(() => RecordSerializer.Deserialize(lines[1]), Throws.Nothing);
                }
            }
            finally
            {
                writer.Dispose();
            }
        }

        [Test]
        public void Write_AfterDispose_Throws()
        {
            var writer = JsonLineWriter.CreateNew(_temp.Path, "disposed");
            writer.Dispose();
            writer.Dispose(); // Idempotent.

            Assert.That(() => writer.Write(TestRecords.SpecExample()), Throws.TypeOf<ObjectDisposedException>());
        }

        [Test]
        public void CreateNew_WhenFolderPathIsAFile_ThrowsRecorderException()
        {
            var file = Path.Combine(_temp.Path, "not-a-folder");
            File.WriteAllText(file, string.Empty);

            var ex = Assert.Throws<RecorderException>(() => JsonLineWriter.CreateNew(file, "x"));
            Assert.That(ex.Message, Does.Contain(file));
        }

        [Test]
        public void CreateNew_OnMissingDrive_ThrowsRecorderException()
        {
            var drive = UnusedDriveLetter();
            if (drive == null)
            {
                Assert.Ignore("Every drive letter is in use.");
            }

            Assert.Throws<RecorderException>(() => JsonLineWriter.CreateNew(drive + @":\CallStackRecorder", "x"));
        }

        internal static char? UnusedDriveLetter()
        {
            var used = DriveInfo.GetDrives().Select(d => char.ToUpperInvariant(d.Name[0])).ToList();
            for (var c = 'Z'; c >= 'D'; c--)
            {
                if (!used.Contains(c))
                {
                    return c;
                }
            }

            return null;
        }
    }
}

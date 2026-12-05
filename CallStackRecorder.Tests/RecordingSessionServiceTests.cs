using System;
using System.IO;
using System.Linq;
using CallStackRecorder.Models;
using CallStackRecorder.Recording;
using CallStackRecorder.Serialization;
using NUnit.Framework;

namespace CallStackRecorder.Tests
{
    [TestFixture]
    public class RecordingSessionServiceTests
    {
        private static readonly DateTime FixedUtc = new DateTime(2026, 12, 6, 5, 55, 30, DateTimeKind.Utc);
        private TempDirectory _temp;

        [SetUp]
        public void SetUp() => _temp = new TempDirectory();

        [TearDown]
        public void TearDown() => _temp.Dispose();

        [Test]
        public void Start_CreatesSessionAndFileNamedAfterLocalStartTime()
        {
            using (var service = new RecordingSessionService(() => FixedUtc))
            {
                var session = service.Start(_temp.Path);

                Assert.That(service.IsRecording);
                Assert.That(service.CurrentSession, Is.SameAs(session));
                Assert.That(session.Id, Is.Not.EqualTo(Guid.Empty));
                Assert.That(session.IsActive);
                Assert.That(File.Exists(session.OutputFilePath));
                var expectedName = "CallStacks_" + FixedUtc.ToLocalTime().ToString("yyyyMMdd_HHmmss") + ".jsonl";
                Assert.That(Path.GetFileName(session.OutputFilePath), Is.EqualTo(expectedName));
            }
        }

        [Test]
        public void Append_AssignsSessionIdAndSequentialHitNumbers()
        {
            using (var service = new RecordingSessionService())
            {
                var session = service.Start(_temp.Path);

                var numbers = Enumerable.Range(0, 5).Select(_ => service.Append(TestRecords.Unnumbered())).ToList();

                Assert.That(numbers, Is.EqualTo(new long[] { 1, 2, 3, 4, 5 }));
                var records = ReadRecords(session.OutputFilePath);
                Assert.That(records.Select(r => r.HitNumber), Is.EqualTo(new long[] { 1, 2, 3, 4, 5 }));
                Assert.That(records.Select(r => r.SessionId).Distinct(), Is.EqualTo(new[] { session.Id.ToString("D") }));
            }
        }

        [Test]
        public void Append_KeepsEveryRepeatedHitOfTheSameBreakpoint()
        {
            using (var service = new RecordingSessionService())
            {
                var session = service.Start(_temp.Path);

                for (var i = 0; i < 15; i++)
                {
                    service.Append(TestRecords.Unnumbered("App.Repository.Save", 245));
                }

                var records = ReadRecords(session.OutputFilePath);
                Assert.That(records, Has.Length.EqualTo(15));
                Assert.That(records.Select(r => r.HitNumber), Is.EqualTo(Enumerable.Range(1, 15).Select(i => (long)i)));
                Assert.That(records.All(r => r.Frames.Single().Function == "App.Repository.Save" && r.Frames.Single().Line == 245));
                Assert.That(session.HitCount, Is.EqualTo(15));
                Assert.That(session.RecordsWritten, Is.EqualTo(15));
            }
        }

        [Test]
        public void Append_PreservesCallOrder()
        {
            using (var service = new RecordingSessionService())
            {
                var session = service.Start(_temp.Path);
                var functions = new[] { "A.First", "B.Second", "A.First", "C.Third" };

                foreach (var function in functions)
                {
                    service.Append(TestRecords.Unnumbered(function));
                }

                Assert.That(ReadRecords(session.OutputFilePath).Select(r => r.Frames[0].Function), Is.EqualTo(functions));
            }
        }

        [Test]
        public void Stop_ClosesFileAndReturnsSummary()
        {
            var service = new RecordingSessionService();
            var started = service.Start(_temp.Path);
            service.Append(TestRecords.Unnumbered());
            service.Append(TestRecords.Unnumbered());

            var stopped = service.Stop();

            Assert.That(stopped, Is.SameAs(started));
            Assert.That(stopped.IsActive, Is.False);
            Assert.That(stopped.StoppedUtc, Is.Not.Null);
            Assert.That(stopped.HitCount, Is.EqualTo(2));
            Assert.That(service.IsRecording, Is.False);
            Assert.That(service.CurrentSession, Is.Null);
            Assert.That(service.LastSession, Is.SameAs(stopped));

            // Exclusive access proves the file handle was released.
            using (new FileStream(stopped.OutputFilePath, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            {
            }
        }

        [Test]
        public void Append_AfterStop_Throws()
        {
            var service = new RecordingSessionService();
            service.Start(_temp.Path);
            service.Stop();

            Assert.Throws<InvalidOperationException>(() => service.Append(TestRecords.Unnumbered()));
        }

        [Test]
        public void Stop_WhenNotRecording_ReturnsNull()
        {
            var service = new RecordingSessionService();

            Assert.That(service.Stop(), Is.Null);
            Assert.That(service.LastSession, Is.Null);
        }

        [Test]
        public void Start_WhileRecording_ThrowsAndKeepsTheActiveSession()
        {
            using (var service = new RecordingSessionService())
            {
                var first = service.Start(_temp.Path);
                service.Append(TestRecords.Unnumbered());

                Assert.Throws<InvalidOperationException>(() => service.Start(_temp.Path));

                Assert.That(service.CurrentSession, Is.SameAs(first));
                Assert.That(service.Append(TestRecords.Unnumbered()), Is.EqualTo(2));
                Assert.That(Directory.GetFiles(_temp.Path), Has.Length.EqualTo(1));
            }
        }

        [Test]
        public void Restart_CreatesNewSessionAndNewFile_EvenWithinTheSameSecond()
        {
            using (var service = new RecordingSessionService(() => FixedUtc))
            {
                var first = service.Start(_temp.Path);
                service.Append(TestRecords.Unnumbered());
                service.Stop();

                var second = service.Start(_temp.Path);
                var hit = service.Append(TestRecords.Unnumbered());

                Assert.That(second.Id, Is.Not.EqualTo(first.Id));
                Assert.That(second.OutputFilePath, Is.Not.EqualTo(first.OutputFilePath));
                Assert.That(second.OutputFilePath, Does.EndWith("_2.jsonl"));
                Assert.That(hit, Is.EqualTo(1), "hit numbers restart in a new session");
                Assert.That(ReadRecords(first.OutputFilePath), Has.Length.EqualTo(1));
            }
        }

        [Test]
        public void Start_InUnusableFolder_ThrowsRecorderExceptionAndDoesNotRecord()
        {
            var file = Path.Combine(_temp.Path, "occupied");
            File.WriteAllText(file, string.Empty);
            var service = new RecordingSessionService();

            Assert.Throws<RecorderException>(() => service.Start(file));

            Assert.That(service.IsRecording, Is.False);
            Assert.That(service.LastSession, Is.Null);
        }

        [Test]
        public void Dispose_StopsTheSession()
        {
            var service = new RecordingSessionService();
            var session = service.Start(_temp.Path);

            service.Dispose();

            Assert.That(session.IsActive, Is.False);
            Assert.That(service.IsRecording, Is.False);
        }

        private static CallStackRecord[] ReadRecords(string path)
        {
            using (var reader = new StreamReader(new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite)))
            {
                return reader.ReadToEnd()
                    .Split(new[] { '\n' }, StringSplitOptions.RemoveEmptyEntries)
                    .Select(RecordSerializer.Deserialize)
                    .ToArray();
            }
        }
    }
}

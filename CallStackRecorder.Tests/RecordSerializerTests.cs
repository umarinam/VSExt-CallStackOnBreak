using System;
using System.Linq;
using CallStackRecorder.Models;
using CallStackRecorder.Serialization;
using Newtonsoft.Json.Linq;
using NUnit.Framework;

namespace CallStackRecorder.Tests
{
    [TestFixture]
    public class RecordSerializerTests
    {
        [Test]
        public void Serialize_WritesOneLine()
        {
            var json = RecordSerializer.Serialize(TestRecords.SpecExample());

            Assert.That(json, Does.Not.Contain("\n"));
            Assert.That(json, Does.Not.Contain("\r"));
        }

        [Test]
        public void Serialize_UsesSpecifiedFieldNamesInOrder()
        {
            var json = JObject.Parse(RecordSerializer.Serialize(TestRecords.SpecExample()));

            Assert.That(json.Properties().Select(p => p.Name), Is.EqualTo(new[]
            {
                "schemaVersion", "sessionId", "hitNumber", "timestampUtc", "processId", "processName", "threadId",
                "threadName", "breakReason", "breakpoint", "frameCount", "frames", "captureDurationMs", "captureWarnings",
            }));
            Assert.That(((JObject)json["frames"][0]).Properties().Select(p => p.Name), Is.EqualTo(new[]
            {
                "index", "module", "function", "file", "line", "language", "userCode",
            }));
            Assert.That(((JObject)json["breakpoint"]).Properties().Select(p => p.Name), Is.EqualTo(new[]
            {
                "function", "file", "line", "hitCount",
            }));
        }

        [Test]
        public void Serialize_MatchesSpecExampleValues()
        {
            var json = JObject.Parse(RecordSerializer.Serialize(TestRecords.SpecExample()));

            Assert.That((int)json["schemaVersion"], Is.EqualTo(1));
            Assert.That((string)json["sessionId"], Is.EqualTo("a812e14c-4301-4a26-a321-41aa96bc3701"));
            Assert.That((long)json["hitNumber"], Is.EqualTo(1));
            Assert.That((int)json["processId"], Is.EqualTo(18240));
            Assert.That((string)json["processName"], Is.EqualTo("PlantDesigner.exe"));
            Assert.That((int)json["threadId"], Is.EqualTo(18244));
            Assert.That((string)json["threadName"], Is.EqualTo("Main Thread"));
            Assert.That((string)json["breakpoint"]["function"], Is.EqualTo("Contoso.Platform.Document.ProcessChanges"));
            Assert.That((int)json["breakpoint"]["line"], Is.EqualTo(245));
            Assert.That((int)json["frameCount"], Is.EqualTo(4));
            Assert.That((string)json["frames"][2]["function"], Is.EqualTo("Contoso::Plant::Api::PersistenceManager::CommitChangeSet"));
            Assert.That((string)json["frames"][2]["language"], Is.EqualTo("C++"));
            Assert.That(json["captureWarnings"], Is.Empty);
        }

        [Test]
        public void Serialize_WritesTimestampAsUtcWithMilliseconds()
        {
            var record = TestRecords.SpecExample();

            var json = RecordSerializer.Serialize(record);

            Assert.That(json, Does.Contain("\"timestampUtc\":\"2026-12-06T05:55:35.240Z\""));
        }

        [Test]
        public void Serialize_ConvertsLocalTimestampToUtc()
        {
            var utc = new DateTime(2026, 12, 6, 5, 55, 35, 240, DateTimeKind.Utc);
            var record = TestRecords.SpecExample();
            record.TimestampUtc = utc.ToLocalTime();

            var json = RecordSerializer.Serialize(record);

            Assert.That(json, Does.Contain("\"timestampUtc\":\"2026-12-06T05:55:35.240Z\""));
        }

        [Test]
        public void Serialize_WritesBreakReasonByName()
        {
            var record = TestRecords.SpecExample();
            record.BreakReason = BreakReason.ExceptionNotHandled;

            var json = RecordSerializer.Serialize(record);

            Assert.That(json, Does.Contain("\"breakReason\":\"ExceptionNotHandled\""));
        }

        [Test]
        public void Serialize_WritesMissingSourceInformationAsExplicitNulls()
        {
            var record = TestRecords.SpecExample();
            record.Frames.Add(new StackFrameRecord { Index = 4, Module = "ntdll.dll", Function = "RtlUserThreadStart", Language = null });
            record.Breakpoint = null;
            record.ThreadName = null;

            var json = JObject.Parse(RecordSerializer.Serialize(record));
            var frame = (JObject)json["frames"][4];

            Assert.That(frame.ContainsKey("file") && frame["file"].Type == JTokenType.Null, "file should be an explicit null");
            Assert.That(frame.ContainsKey("line") && frame["line"].Type == JTokenType.Null, "line should be an explicit null");
            Assert.That(frame["language"].Type, Is.EqualTo(JTokenType.Null));
            Assert.That(json["breakpoint"].Type, Is.EqualTo(JTokenType.Null));
            Assert.That(json["threadName"].Type, Is.EqualTo(JTokenType.Null));
            Assert.That((int)json["frameCount"], Is.EqualTo(5));
        }

        [Test]
        public void Serialize_EscapesLineBreaksAndQuotesInsideValues()
        {
            var record = TestRecords.SpecExample();
            record.Frames[0].Function = "Outer<\"T\">\r\n::Inner\tλ";
            record.CaptureWarnings.Add("line one\nline two");

            var json = RecordSerializer.Serialize(record);

            Assert.That(json, Does.Not.Contain("\n"));
            var roundTrip = RecordSerializer.Deserialize(json);
            Assert.That(roundTrip.Frames[0].Function, Is.EqualTo("Outer<\"T\">\r\n::Inner\tλ"));
            Assert.That(roundTrip.CaptureWarnings.Single(), Is.EqualTo("line one\nline two"));
        }

        [Test]
        public void Deserialize_RoundTripsEveryField()
        {
            var original = TestRecords.SpecExample();
            original.CaptureWarnings.Add("warning");

            var copy = RecordSerializer.Deserialize(RecordSerializer.Serialize(original));

            Assert.That(RecordSerializer.Serialize(copy), Is.EqualTo(RecordSerializer.Serialize(original)));
            Assert.That(copy.TimestampUtc, Is.EqualTo(original.TimestampUtc));
            Assert.That(copy.TimestampUtc.Kind, Is.EqualTo(DateTimeKind.Utc));
        }
    }
}

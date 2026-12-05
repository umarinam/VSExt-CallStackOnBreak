using System;
using System.Globalization;
using Newtonsoft.Json;

namespace CallStackRecorder.Serialization
{
    /// <summary>Writes timestamps as ISO 8601 UTC with millisecond precision, for example 2026-12-06T05:55:35.240Z.</summary>
    public sealed class UtcTimestampConverter : JsonConverter<DateTime>
    {
        /// <summary>The exact on-disk format.</summary>
        public const string Format = "yyyy-MM-dd'T'HH:mm:ss.fff'Z'";

        /// <inheritdoc />
        public override void WriteJson(JsonWriter writer, DateTime value, JsonSerializer serializer)
        {
            writer.WriteValue(ToUtc(value).ToString(Format, CultureInfo.InvariantCulture));
        }

        /// <inheritdoc />
        public override DateTime ReadJson(JsonReader reader, Type objectType, DateTime existingValue, bool hasExistingValue, JsonSerializer serializer)
        {
            if (reader.Value is DateTime parsed)
            {
                return ToUtc(parsed);
            }

            var text = Convert.ToString(reader.Value, CultureInfo.InvariantCulture);
            return DateTime.Parse(text, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal);
        }

        // An Unspecified kind is treated as UTC: every timestamp the recorder creates comes from DateTime.UtcNow.
        private static DateTime ToUtc(DateTime value)
        {
            switch (value.Kind)
            {
                case DateTimeKind.Local:
                    return value.ToUniversalTime();
                case DateTimeKind.Unspecified:
                    return DateTime.SpecifyKind(value, DateTimeKind.Utc);
                default:
                    return value;
            }
        }
    }
}

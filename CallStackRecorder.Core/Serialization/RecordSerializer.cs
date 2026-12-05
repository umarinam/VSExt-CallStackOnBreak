using System.Globalization;
using System.IO;
using CallStackRecorder.Models;
using Newtonsoft.Json;

namespace CallStackRecorder.Serialization
{
    /// <summary>Converts records to and from single-line JSON.</summary>
    public static class RecordSerializer
    {
        private static readonly JsonSerializerSettings Settings = new JsonSerializerSettings
        {
            Formatting = Formatting.None,
            // Missing values are written as explicit nulls so every record has the same shape.
            NullValueHandling = NullValueHandling.Include,
            DateParseHandling = DateParseHandling.None,
            Culture = CultureInfo.InvariantCulture,
        };

        private static readonly JsonSerializer Serializer = JsonSerializer.Create(Settings);

        /// <summary>
        /// Serialises a record as one line of JSON. JSON escapes control characters inside strings,
        /// so the result never contains a line break.
        /// </summary>
        public static string Serialize(CallStackRecord record)
        {
            using (var writer = new StringWriter(CultureInfo.InvariantCulture))
            {
                Serializer.Serialize(writer, record);
                return writer.ToString();
            }
        }

        /// <summary>Reads a record written by <see cref="Serialize"/>.</summary>
        public static CallStackRecord Deserialize(string line)
        {
            return JsonConvert.DeserializeObject<CallStackRecord>(line, Settings);
        }
    }
}

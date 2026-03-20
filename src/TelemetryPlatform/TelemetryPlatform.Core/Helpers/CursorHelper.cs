// =============================================================================
// CursorHelper.cs
// Traces to: L2-2.2 (Cursor Token Implementation)
// Description: Encodes and decodes opaque cursor tokens for keyset pagination.
//              The cursor is a Base64-encoded JSON payload containing the last
//              seen UST timestamp and document ID, enabling efficient N1QL
//              keyset queries.
// =============================================================================

using System;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace TelemetryPlatform.Core.Helpers
{
    /// <summary>
    /// Internal representation of the cursor payload.
    /// </summary>
    public sealed class CursorPayload
    {
        [JsonPropertyName("lastUst")]
        public string LastUst { get; set; } = string.Empty;

        [JsonPropertyName("lastId")]
        public string LastId { get; set; } = string.Empty;
    }

    /// <summary>
    /// Provides encoding and decoding of opaque cursor tokens used for
    /// keyset-based pagination of data point queries.
    /// </summary>
    public static class CursorHelper
    {
        private static readonly JsonSerializerOptions SerializerOptions = new()
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
        };

        /// <summary>
        /// Encodes a cursor payload into a URL-safe Base64 token.
        /// </summary>
        /// <param name="lastUst">The UST timestamp of the last item on the current page (ISO 8601).</param>
        /// <param name="lastId">The Couchbase document ID (META().id) of the last item on the current page.</param>
        /// <returns>A Base64-encoded cursor string.</returns>
        /// <exception cref="ArgumentException">Thrown when lastUst or lastId is null or whitespace.</exception>
        public static string Encode(string lastUst, string lastId)
        {
            if (string.IsNullOrWhiteSpace(lastUst))
                throw new ArgumentException("lastUst must not be null or empty.", nameof(lastUst));
            if (string.IsNullOrWhiteSpace(lastId))
                throw new ArgumentException("lastId must not be null or empty.", nameof(lastId));

            var payload = new CursorPayload
            {
                LastUst = lastUst,
                LastId = lastId
            };

            var json = JsonSerializer.Serialize(payload, SerializerOptions);
            var bytes = Encoding.UTF8.GetBytes(json);
            return Convert.ToBase64String(bytes);
        }

        /// <summary>
        /// Decodes a Base64 cursor token into its constituent parts.
        /// </summary>
        /// <param name="cursor">The Base64-encoded cursor token.</param>
        /// <returns>The decoded <see cref="CursorPayload"/>.</returns>
        /// <exception cref="CursorFormatException">
        /// Thrown when the cursor is not valid Base64, not valid JSON,
        /// or does not contain the required fields.
        /// </exception>
        public static CursorPayload Decode(string cursor)
        {
            if (string.IsNullOrWhiteSpace(cursor))
                throw new CursorFormatException("Cursor token must not be null or empty.");

            byte[] bytes;
            try
            {
                bytes = Convert.FromBase64String(cursor);
            }
            catch (FormatException ex)
            {
                throw new CursorFormatException("Cursor token is not valid Base64.", ex);
            }

            string json;
            try
            {
                json = Encoding.UTF8.GetString(bytes);
            }
            catch (Exception ex)
            {
                throw new CursorFormatException("Cursor token contains invalid UTF-8 data.", ex);
            }

            CursorPayload? payload;
            try
            {
                payload = JsonSerializer.Deserialize<CursorPayload>(json, SerializerOptions);
            }
            catch (JsonException ex)
            {
                throw new CursorFormatException("Cursor token contains invalid JSON.", ex);
            }

            if (payload is null)
                throw new CursorFormatException("Cursor token deserialized to null.");

            if (string.IsNullOrWhiteSpace(payload.LastUst))
                throw new CursorFormatException("Cursor token is missing required field 'lastUst'.");

            if (string.IsNullOrWhiteSpace(payload.LastId))
                throw new CursorFormatException("Cursor token is missing required field 'lastId'.");

            // Validate that lastUst is a parseable ISO 8601 timestamp
            if (!DateTimeOffset.TryParse(payload.LastUst, out _))
                throw new CursorFormatException("Cursor token field 'lastUst' is not a valid ISO 8601 timestamp.");

            return payload;
        }

        /// <summary>
        /// Attempts to decode a cursor token, returning false on failure instead of throwing.
        /// </summary>
        /// <param name="cursor">The Base64-encoded cursor token.</param>
        /// <param name="payload">The decoded payload, or null on failure.</param>
        /// <returns>True if decoding succeeded; false otherwise.</returns>
        public static bool TryDecode(string cursor, out CursorPayload? payload)
        {
            try
            {
                payload = Decode(cursor);
                return true;
            }
            catch (CursorFormatException)
            {
                payload = null;
                return false;
            }
        }
    }

    /// <summary>
    /// Exception thrown when a cursor token cannot be decoded due to
    /// invalid format, tampering, or missing required fields.
    /// </summary>
    public sealed class CursorFormatException : Exception
    {
        public CursorFormatException(string message)
            : base(message)
        {
        }

        public CursorFormatException(string message, Exception innerException)
            : base(message, innerException)
        {
        }
    }
}

// =============================================================================
// CursorHelperTests.cs
// Traces to: L2-2.2 (Cursor Token Implementation)
// Description: Unit tests verifying cursor token encoding, decoding, round-trip
//              fidelity, and rejection of tampered or malformed tokens.
// =============================================================================

using System;
using System.Text;
using System.Text.Json;
using TelemetryPlatform.Core.Helpers;
using Xunit;

namespace TelemetryPlatform.Tests.Unit
{
    public sealed class CursorHelperTests
    {
        // =====================================================================
        // Encode tests
        // =====================================================================

        [Fact]
        public void Encode_ValidInputs_ReturnsBase64String()
        {
            var lastUst = "2025-01-15T10:30:00.123Z";
            var lastId = "SENSOR_001::2025-01-15T10:30:00.123Z";

            var token = CursorHelper.Encode(lastUst, lastId);

            Assert.False(string.IsNullOrWhiteSpace(token));
            // Verify the token is valid Base64
            var bytes = Convert.FromBase64String(token);
            Assert.NotEmpty(bytes);
        }

        [Theory]
        [InlineData(null, "some-id")]
        [InlineData("", "some-id")]
        [InlineData("   ", "some-id")]
        [InlineData("2025-01-15T10:30:00Z", null)]
        [InlineData("2025-01-15T10:30:00Z", "")]
        [InlineData("2025-01-15T10:30:00Z", "   ")]
        public void Encode_NullOrWhitespaceInputs_ThrowsArgumentException(string? lastUst, string? lastId)
        {
            Assert.Throws<ArgumentException>(() => CursorHelper.Encode(lastUst!, lastId!));
        }

        // =====================================================================
        // Decode tests
        // =====================================================================

        [Fact]
        public void Decode_ValidToken_ReturnsCorrectPayload()
        {
            var json = JsonSerializer.Serialize(new { lastUst = "2025-06-01T12:00:00.000Z", lastId = "ID_42::2025-06-01T12:00:00.000Z" });
            var token = Convert.ToBase64String(Encoding.UTF8.GetBytes(json));

            var payload = CursorHelper.Decode(token);

            Assert.Equal("2025-06-01T12:00:00.000Z", payload.LastUst);
            Assert.Equal("ID_42::2025-06-01T12:00:00.000Z", payload.LastId);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        public void Decode_NullOrEmpty_ThrowsCursorFormatException(string? cursor)
        {
            Assert.Throws<CursorFormatException>(() => CursorHelper.Decode(cursor!));
        }

        [Fact]
        public void Decode_InvalidBase64_ThrowsCursorFormatException()
        {
            Assert.Throws<CursorFormatException>(() => CursorHelper.Decode("!!!not-base64!!!"));
        }

        [Fact]
        public void Decode_ValidBase64ButInvalidJson_ThrowsCursorFormatException()
        {
            var token = Convert.ToBase64String(Encoding.UTF8.GetBytes("this is not json"));
            Assert.Throws<CursorFormatException>(() => CursorHelper.Decode(token));
        }

        [Fact]
        public void Decode_MissingLastUst_ThrowsCursorFormatException()
        {
            var json = JsonSerializer.Serialize(new { lastId = "some-id" });
            var token = Convert.ToBase64String(Encoding.UTF8.GetBytes(json));
            Assert.Throws<CursorFormatException>(() => CursorHelper.Decode(token));
        }

        [Fact]
        public void Decode_MissingLastId_ThrowsCursorFormatException()
        {
            var json = JsonSerializer.Serialize(new { lastUst = "2025-01-01T00:00:00Z" });
            var token = Convert.ToBase64String(Encoding.UTF8.GetBytes(json));
            Assert.Throws<CursorFormatException>(() => CursorHelper.Decode(token));
        }

        [Fact]
        public void Decode_InvalidUstFormat_ThrowsCursorFormatException()
        {
            var json = JsonSerializer.Serialize(new { lastUst = "not-a-timestamp", lastId = "some-id" });
            var token = Convert.ToBase64String(Encoding.UTF8.GetBytes(json));
            Assert.Throws<CursorFormatException>(() => CursorHelper.Decode(token));
        }

        [Fact]
        public void Decode_TamperedToken_ThrowsCursorFormatException()
        {
            // Start with a valid token, then corrupt it
            var token = CursorHelper.Encode("2025-01-01T00:00:00.000Z", "ID::2025-01-01T00:00:00.000Z");
            var corrupted = token[..^4] + "XXXX";
            Assert.Throws<CursorFormatException>(() => CursorHelper.Decode(corrupted));
        }

        // =====================================================================
        // Round-trip tests
        // =====================================================================

        [Fact]
        public void Encode_Decode_RoundTrip_PreservesValues()
        {
            var lastUst = "2025-03-20T14:30:00.999Z";
            var lastId = "SENSOR_ABC::2025-03-20T14:30:00.999Z";

            var token = CursorHelper.Encode(lastUst, lastId);
            var payload = CursorHelper.Decode(token);

            Assert.Equal(lastUst, payload.LastUst);
            Assert.Equal(lastId, payload.LastId);
        }

        [Fact]
        public void Encode_Decode_RoundTrip_WithSpecialCharacters()
        {
            var lastUst = "2025-12-31T23:59:59.999+05:30";
            var lastId = "SENSOR/with spaces::2025-12-31T23:59:59.999+05:30";

            var token = CursorHelper.Encode(lastUst, lastId);
            var payload = CursorHelper.Decode(token);

            Assert.Equal(lastUst, payload.LastUst);
            Assert.Equal(lastId, payload.LastId);
        }

        [Fact]
        public void Encode_ProducesDifferentTokensForDifferentInputs()
        {
            var token1 = CursorHelper.Encode("2025-01-01T00:00:00.000Z", "ID_A::2025-01-01T00:00:00.000Z");
            var token2 = CursorHelper.Encode("2025-01-01T00:00:00.001Z", "ID_B::2025-01-01T00:00:00.001Z");

            Assert.NotEqual(token1, token2);
        }

        // =====================================================================
        // TryDecode tests
        // =====================================================================

        [Fact]
        public void TryDecode_ValidToken_ReturnsTrueWithPayload()
        {
            var token = CursorHelper.Encode("2025-06-15T08:00:00.000Z", "S1::2025-06-15T08:00:00.000Z");

            var success = CursorHelper.TryDecode(token, out var payload);

            Assert.True(success);
            Assert.NotNull(payload);
            Assert.Equal("2025-06-15T08:00:00.000Z", payload!.LastUst);
            Assert.Equal("S1::2025-06-15T08:00:00.000Z", payload.LastId);
        }

        [Fact]
        public void TryDecode_InvalidToken_ReturnsFalseWithNull()
        {
            var success = CursorHelper.TryDecode("garbage", out var payload);

            Assert.False(success);
            Assert.Null(payload);
        }

        [Fact]
        public void TryDecode_EmptyString_ReturnsFalseWithNull()
        {
            var success = CursorHelper.TryDecode("", out var payload);

            Assert.False(success);
            Assert.Null(payload);
        }
    }
}

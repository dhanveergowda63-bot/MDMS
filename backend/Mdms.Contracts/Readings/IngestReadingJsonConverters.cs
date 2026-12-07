using System.Buffers;
using System.Buffers.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Mdms.Contracts.Readings;

internal sealed class IngestTimestampConverter : JsonConverter<DateTimeOffset?>
{
    public override DateTimeOffset? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType != JsonTokenType.String)
            throw new JsonException("ReadAt must be a JSON string.");

        string input = reader.GetString()!;
        if (!input.Contains('T') ||
            !(input.EndsWith('Z') || (input.Length >= 6 && input[^6] is '+' or '-' && input[^3] == ':')) ||
            !reader.TryGetDateTimeOffset(out var timestamp))
        {
            return null;
        }

        // PostgreSQL stores microseconds. Extra trailing zeroes describe the same instant.
        int point = input.IndexOf('.');
        int offsetStart = input.EndsWith('Z') ? input.Length - 1 : input.Length - 6;
        if (point >= 0 && offsetStart > point + 7 &&
            input.AsSpan(point + 7, offsetStart - point - 7).IndexOfAnyExcept('0') >= 0)
        {
            return null;
        }

        return timestamp.ToUniversalTime();
    }

    public override void Write(Utf8JsonWriter writer, DateTimeOffset? value, JsonSerializerOptions options) =>
        writer.WriteStringValue(value!.Value);
}

internal sealed class IngestRegisterConverter : JsonConverter<decimal?>
{
    public override decimal? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType != JsonTokenType.Number)
            throw new JsonException("RegisterKwh must be a JSON number.");

        ReadOnlySpan<byte> number = reader.HasValueSequence ? reader.ValueSequence.ToArray() : reader.ValueSpan;
        // Decimal parsing can round a JSON number before the database precision check sees it.
        return HasKwhPrecision(number) && reader.TryGetDecimal(out decimal value) ? value : null;
    }

    private static bool HasKwhPrecision(ReadOnlySpan<byte> number)
    {
        int exponentStart = number.IndexOfAny((byte)'e', (byte)'E');
        var mantissa = exponentStart >= 0 ? number[..exponentStart] : number;
        int lastNonZero = mantissa.LastIndexOfAnyInRange((byte)'1', (byte)'9');
        if (lastNonZero < 0)
            return true;

        int exponent = 0;
        if (exponentStart >= 0 && !Utf8Parser.TryParse(number[(exponentStart + 1)..], out exponent, out _))
            return false;

        int point = mantissa.IndexOf((byte)'.');
        int fractionalDigits = point < 0 ? 0 : mantissa.Length - point - 1;
        int trailingZeroes = mantissa.Length - lastNonZero - 1 - (point > lastNonZero ? 1 : 0);
        return (long)fractionalDigits - trailingZeroes - exponent <= 3;
    }

    public override void Write(Utf8JsonWriter writer, decimal? value, JsonSerializerOptions options) =>
        writer.WriteNumberValue(value!.Value);
}

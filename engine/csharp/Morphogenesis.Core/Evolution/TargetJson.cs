using System.Text;
using System.Text.Json;
using Morphogenesis.Core.Geometry;

namespace Morphogenesis.Core.Evolution;

/// <summary>
/// Human readable JSON import/export for target shapes. The on-disk format
/// (morphogenesis.target v1) is:
/// {
///   "format": "morphogenesis.target",
///   "version": 1,
///   "name": "sphere",
///   "points": [[0, 1, 0], [-1, 0, 0], ...]
/// }
/// Points are normalized to [-1, 1]; the simulation scale is applied on top
/// with <see cref="TargetShape.Scaled"/>. Parsing is tolerant on the format
/// and version fields so hand-written files stay terse.
/// </summary>
public static class TargetJson
{
    public const string Format = "morphogenesis.target";

    public const int Version = 1;

    public static TargetShape Parse(string json)
    {
        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(json);
        }
        catch (JsonException e)
        {
            throw new InvalidTargetException($"Malformed target JSON: {e.Message}");
        }
        using (document)
        {
            return FromElement(document.RootElement);
        }
    }

    public static TargetShape LoadFile(string path) => Parse(File.ReadAllText(path));

    public static string Serialize(TargetShape target)
    {
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream, new JsonWriterOptions { Indented = true }))
        {
            writer.WriteStartObject();
            writer.WriteString("format", Format);
            writer.WriteNumber("version", Version);
            writer.WriteString("name", target.Name);
            writer.WritePropertyName("points");
            writer.WriteStartArray();
            foreach (Vec3 point in target.Points)
            {
                writer.WriteStartArray();
                writer.WriteNumberValue(point.X);
                writer.WriteNumberValue(point.Y);
                writer.WriteNumberValue(point.Z);
                writer.WriteEndArray();
            }
            writer.WriteEndArray();
            writer.WriteEndObject();
        }
        return Encoding.UTF8.GetString(stream.ToArray());
    }

    public static void SaveFile(TargetShape target, string path)
    {
        string? directory = Path.GetDirectoryName(Path.GetFullPath(path));
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }
        File.WriteAllText(path, Serialize(target));
    }

    private static TargetShape FromElement(JsonElement root)
    {
        if (root.ValueKind != JsonValueKind.Object)
        {
            throw new InvalidTargetException("Target JSON must be an object.");
        }
        if (!root.TryGetProperty("points", out JsonElement pointsElement)
            || pointsElement.ValueKind != JsonValueKind.Array
            || pointsElement.GetArrayLength() == 0)
        {
            throw new InvalidTargetException("Target JSON must contain a non-empty 'points' array.");
        }
        var points = new List<Vec3>(pointsElement.GetArrayLength());
        foreach (JsonElement point in pointsElement.EnumerateArray())
        {
            if (point.ValueKind != JsonValueKind.Array || point.GetArrayLength() != 3)
            {
                throw new InvalidTargetException("Every target point must be an [x, y, z] array.");
            }
            var coordinates = new double[3];
            for (int i = 0; i < 3; i++)
            {
                JsonElement coordinate = point[i];
                if (coordinate.ValueKind != JsonValueKind.Number
                    || !coordinate.TryGetDouble(out double value)
                    || !double.IsFinite(value))
                {
                    throw new InvalidTargetException("Target point coordinates must be finite numbers.");
                }
                coordinates[i] = value;
            }
            points.Add(new Vec3(coordinates[0], coordinates[1], coordinates[2]));
        }
        string name = root.TryGetProperty("name", out JsonElement nameElement)
            ? nameElement.GetString() ?? "custom"
            : "custom";
        return new TargetShape(name, points);
    }
}

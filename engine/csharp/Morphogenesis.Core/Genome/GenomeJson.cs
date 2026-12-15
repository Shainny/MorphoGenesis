using System.Text.Json;
using System.Text.Json.Serialization;
using Morphogenesis.Core.Geometry;

namespace Morphogenesis.Core.Genetics;

/// <summary>
/// Human readable JSON import/export for genomes. The on-disk format is:
/// {
///   "format": "morphogenesis.genome",
///   "version": 1,
///   "name": "sphere",
///   "cellSpacing": 1.0,
///   "genes": [ { "direction": [1, 0, 0], "startIndex": 1, "divisions": 4 } ]
/// }
/// </summary>
public static class GenomeJson
{
    private static readonly JsonSerializerOptions Options = new JsonSerializerOptions
    {
        WriteIndented = true,
        Converters = { new GeneJsonConverter() }
    };

    public static string Serialize(Genome genome)
    {
        var dto = new GenomeDto
        {
            Format = Genome.Format,
            Version = Genome.Version,
            Name = genome.Name,
            CellSpacing = genome.CellSpacing,
            Genes = genome.Genes
        };
        return JsonSerializer.Serialize(dto, Options);
    }

    public static Genome Deserialize(string json)
    {
        GenomeDto? dto;
        try
        {
            dto = JsonSerializer.Deserialize<GenomeDto>(json, Options);
        }
        catch (JsonException e)
        {
            throw new InvalidGenomeException($"Malformed genome JSON: {e.Message}");
        }
        if (dto == null)
        {
            throw new InvalidGenomeException("Genome JSON is empty.");
        }
        if (dto.Genes == null || dto.Genes.Count == 0)
        {
            throw new InvalidGenomeException("Genome JSON contains no genes.");
        }
        var genome = new Genome
        {
            Name = string.IsNullOrEmpty(dto.Name) ? "unnamed" : dto.Name,
            CellSpacing = dto.CellSpacing.HasValue && dto.CellSpacing.Value > 0.0 ? dto.CellSpacing.Value : 1.0,
            Genes = dto.Genes
        };
        genome.Validate();
        return genome;
    }

    public static Genome LoadFile(string path) => Deserialize(File.ReadAllText(path));

    public static void SaveFile(Genome genome, string path)
    {
        string? directory = Path.GetDirectoryName(Path.GetFullPath(path));
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }
        File.WriteAllText(path, Serialize(genome));
    }
}

internal sealed class GenomeDto
{
    [JsonPropertyName("format")]
    public string Format { get; set; } = Genome.Format;

    [JsonPropertyName("version")]
    public int Version { get; set; } = Genome.Version;

    [JsonPropertyName("name")]
    public string Name { get; set; } = "unnamed";

    [JsonPropertyName("cellSpacing")]
    public double? CellSpacing { get; set; } = 1.0;

    [JsonPropertyName("genes")]
    public List<Gene> Genes { get; set; } = new List<Gene>();
}

/// <summary>
/// Serializes the direction as a compact [x, y, z] array and accepts both an
/// array and a full object when reading, so hand-written genomes stay terse.
/// </summary>
public sealed class GeneJsonConverter : JsonConverter<Gene>
{
    public override Gene Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType == JsonTokenType.StartArray)
        {
            double[]? values = JsonSerializer.Deserialize<double[]>(ref reader);
            if (values == null || values.Length < 3)
            {
                throw new InvalidGenomeException("A gene direction array must contain three numbers.");
            }
            return new Gene(new Vec3(values[0], values[1], values[2]), 0, 1);
        }

        using JsonDocument document = JsonDocument.ParseValue(ref reader);
        JsonElement root = document.RootElement;
        Vec3 direction = Vec3.UnitX;
        if (root.TryGetProperty("direction", out JsonElement directionElement))
        {
            if (directionElement.ValueKind == JsonValueKind.Array && directionElement.GetArrayLength() >= 3)
            {
                direction = new Vec3(
                    directionElement[0].GetDouble(),
                    directionElement[1].GetDouble(),
                    directionElement[2].GetDouble());
            }
            else if (directionElement.ValueKind == JsonValueKind.Object)
            {
                direction = new Vec3(
                    directionElement.GetProperty("x").GetDouble(),
                    directionElement.GetProperty("y").GetDouble(),
                    directionElement.GetProperty("z").GetDouble());
            }
        }
        int startIndex = root.TryGetProperty("startIndex", out JsonElement startElement) ? startElement.GetInt32() : 0;
        int divisions = root.TryGetProperty("divisions", out JsonElement divisionsElement) ? divisionsElement.GetInt32() : 1;
        return new Gene(direction, startIndex, divisions);
    }

    public override void Write(Utf8JsonWriter writer, Gene value, JsonSerializerOptions options)
    {
        writer.WriteStartObject();
        writer.WritePropertyName("direction");
        writer.WriteStartArray();
        writer.WriteNumberValue(value.Direction.X);
        writer.WriteNumberValue(value.Direction.Y);
        writer.WriteNumberValue(value.Direction.Z);
        writer.WriteEndArray();
        writer.WritePropertyName("startIndex");
        writer.WriteNumberValue(value.StartIndex);
        writer.WritePropertyName("divisions");
        writer.WriteNumberValue(value.Divisions);
        writer.WriteEndObject();
    }
}

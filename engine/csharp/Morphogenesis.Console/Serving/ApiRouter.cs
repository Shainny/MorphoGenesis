using System.Text;
using System.Text.Json;
using Morphogenesis.Core.Evolution;
using Morphogenesis.Core.Genetics;
using Morphogenesis.Core.Simulations;

namespace Morphogenesis.Console.Serving;

/// <summary>
/// Handles the viewer's requests: static files (viewer, engine scripts,
/// samples, docs) and the engine API that lets the browser viewer drive the
/// C# engine.
///
///   GET  /api/engine-info  identifies the server-side engine
///   POST /api/simulate     develops a genome and returns the full cell
///                          cluster, the development stats and the fitness
///                          against the target given in the request
///
/// Only paths under the whitelisted asset prefixes escape the viewer root,
/// and every resolved path must stay inside its root directory.
/// </summary>
public sealed class ApiRouter
{
    private static readonly string[] AssetPrefixes = { "/engine/", "/samples/", "/docs/" };

    private static readonly Dictionary<string, string> ContentTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        [".html"] = "text/html; charset=utf-8",
        [".js"] = "text/javascript; charset=utf-8",
        [".css"] = "text/css; charset=utf-8",
        [".json"] = "application/json",
        [".md"] = "text/markdown; charset=utf-8",
        [".gif"] = "image/gif",
        [".png"] = "image/png",
        [".svg"] = "image/svg+xml",
        [".ico"] = "image/x-icon"
    };

    private readonly string _viewerRoot;

    private readonly string _assetsRoot;

    public ApiRouter(string viewerRoot, string assetsRoot)
    {
        _viewerRoot = Path.GetFullPath(viewerRoot);
        _assetsRoot = Path.GetFullPath(assetsRoot);
    }

    public HttpResponse Handle(HttpRequest request)
    {
        if (request.Path.StartsWith("/api/", StringComparison.Ordinal))
        {
            return HandleApi(request);
        }
        if (request.Method != "GET" && request.Method != "HEAD")
        {
            return HttpResponse.Text(405, "Method not allowed.\n", "text/plain");
        }
        return ServeStatic(request.Path);
    }

    private HttpResponse HandleApi(HttpRequest request)
    {
        if (request.Path == "/api/engine-info")
        {
            if (request.Method != "GET")
            {
                return HttpResponse.Text(405, "Method not allowed.\n", "text/plain");
            }
            return HttpResponse.Json(
                "{\"engine\":\"csharp\",\"name\":\"Morphogenesis.Core\",\"genomeFormat\":\"morphogenesis.genome\",\"genomeVersion\":1}");
        }
        if (request.Path == "/api/simulate")
        {
            if (request.Method != "POST")
            {
                return HttpResponse.Text(405, "Method not allowed.\n", "text/plain");
            }
            return Simulate(request.Body);
        }
        return HttpResponse.Text(404, "Unknown API endpoint.\n", "text/plain");
    }

    private HttpResponse Simulate(byte[]? body)
    {
        if (body == null || body.Length == 0)
        {
            return HttpResponse.Text(400, "Missing JSON body.\n", "text/plain");
        }
        JsonElement root;
        try
        {
            root = JsonDocument.Parse(Encoding.UTF8.GetString(body)).RootElement;
        }
        catch (JsonException e)
        {
            return HttpResponse.Text(400, $"Malformed JSON: {e.Message}\n", "text/plain");
        }
        if (!root.TryGetProperty("genome", out JsonElement genomeElement))
        {
            return HttpResponse.Text(400, "Missing 'genome' property.\n", "text/plain");
        }
        Genome genome;
        try
        {
            genome = GenomeJson.Deserialize(genomeElement.GetRawText());
        }
        catch (InvalidGenomeException e)
        {
            return HttpResponse.Text(400, $"Invalid genome: {e.Message}\n", "text/plain");
        }
        var simulationOptions = new SimulationOptions
        {
            MaxCycles = GetInt(root, "maxCycles", 48),
            MaxCells = GetInt(root, "maxCells", 8192)
        };
        double blockedPenalty = GetDouble(root, "blockedDivisionPenalty", Fitness.BlockedDivisionPenalty);
        ITargetShape? target = null;
        int targetPointCount = 150;
        if (root.TryGetProperty("target", out JsonElement targetElement)
            && targetElement.ValueKind == JsonValueKind.Object)
        {
            string shape = targetElement.TryGetProperty("shape", out JsonElement shapeElement)
                ? shapeElement.GetString() ?? "sphere"
                : "sphere";
            double size = GetDouble(targetElement, "size", 3.0);
            targetPointCount = GetInt(targetElement, "points", 150);
            target = TargetShapes.FromName(shape, size);
        }
        SimulationResult result = new Simulation().Run(genome, simulationOptions);
        double? fitness = null;
        if (target != null)
        {
            fitness = Fitness.Evaluate(
                result,
                genome,
                target.SamplePoints(targetPointCount),
                blockedPenalty,
                Fitness.UnexpressedGenePenalty,
                Fitness.RunawayGrowthPenalty);
        }
        return HttpResponse.Json(WriteSimulateResponse(result, fitness));
    }

    private static string WriteSimulateResponse(SimulationResult result, double? fitness)
    {
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream))
        {
            writer.WriteStartObject();
            writer.WriteString("engine", "csharp");
            writer.WritePropertyName("cells");
            writer.WriteStartArray();
            foreach (Cell cell in result.Cells)
            {
                writer.WriteStartObject();
                writer.WriteNumber("x", cell.Position.X);
                writer.WriteNumber("y", cell.Position.Y);
                writer.WriteNumber("z", cell.Position.Z);
                writer.WriteNumber("pc", cell.ProgramCounter);
                writer.WriteNumber("energy", cell.Energy);
                writer.WriteNumber("cycle", cell.BirthCycle);
                writer.WriteNumber("parent", cell.ParentIndex);
                writer.WriteEndObject();
            }
            writer.WriteEndArray();
            writer.WriteNumber("cyclesRun", result.CyclesRun);
            writer.WriteBoolean("hitCellLimit", result.HitCellLimit);
            writer.WriteNumber("blockedDivisions", result.BlockedDivisions);
            writer.WriteBoolean("stoppedNaturally", result.StoppedNaturally);
            writer.WritePropertyName("readGenes");
            writer.WriteStartArray();
            for (int i = 0; i < result.ReadGenes.Length; i++)
            {
                writer.WriteBooleanValue(result.ReadGenes[i]);
            }
            writer.WriteEndArray();
            writer.WriteNumber("expressedGenes", result.ExpressedGenes);
            writer.WritePropertyName("fitness");
            if (fitness.HasValue)
            {
                writer.WriteNumberValue(fitness.Value);
            }
            else
            {
                writer.WriteNullValue();
            }
            writer.WriteEndObject();
        }
        return Encoding.UTF8.GetString(stream.ToArray());
    }

    private HttpResponse ServeStatic(string path)
    {
        string relative = path == "/" ? "index.html" : path.TrimStart('/');
        string root;
        if (AssetPrefixes.Any(prefix => relative.StartsWith(prefix.TrimStart('/'), StringComparison.Ordinal)))
        {
            root = _assetsRoot;
        }
        else
        {
            root = _viewerRoot;
        }
        string fullPath = Path.GetFullPath(Path.Combine(root, relative));
        if (!IsInside(fullPath, root))
        {
            return HttpResponse.Text(404, "Not found.\n", "text/plain");
        }
        if (!File.Exists(fullPath))
        {
            return HttpResponse.Text(404, "Not found.\n", "text/plain");
        }
        string extension = Path.GetExtension(fullPath);
        string contentType = ContentTypes.TryGetValue(extension, out string? type)
            ? type
            : "application/octet-stream";
        return HttpResponse.Bytes(200, contentType, File.ReadAllBytes(fullPath));
    }

    private static bool IsInside(string fullPath, string root)
    {
        return fullPath.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.Ordinal)
            || fullPath.StartsWith(root + Path.AltDirectorySeparatorChar, StringComparison.Ordinal)
            || fullPath == root;
    }

    private static int GetInt(JsonElement element, string name, int fallback)
    {
        return element.TryGetProperty(name, out JsonElement value) && value.TryGetInt32(out int parsed)
            ? parsed
            : fallback;
    }

    private static double GetDouble(JsonElement element, string name, double fallback)
    {
        return element.TryGetProperty(name, out JsonElement value) && value.TryGetDouble(out double parsed)
            ? parsed
            : fallback;
    }
}

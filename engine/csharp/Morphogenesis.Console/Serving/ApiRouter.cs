using System.Text;
using System.Text.Json;
using Morphogenesis.Core.Evolution;
using Morphogenesis.Core.Genetics;
using Morphogenesis.Core.Geometry;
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
///   POST /api/evolution/start | /stop | /reset
///                          commands the background genetic algorithm
///   GET  /api/evolution/status
///                          snapshot of the running or last evolution
///
/// Only paths under the whitelisted asset prefixes escape the viewer root,
/// and every resolved path must stay inside its root directory.
/// </summary>
public sealed class ApiRouter
{
    private const int MaxTargetPoints = 5000;

    private const double DefaultTargetScale = 10.0;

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

    private readonly EvolutionRunner _evolution = new();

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
        if (request.Path == "/api/evolution/status")
        {
            if (request.Method != "GET")
            {
                return HttpResponse.Text(405, "Method not allowed.\n", "text/plain");
            }
            return HttpResponse.Json(WriteEvolutionStatus(_evolution.Snapshot()));
        }
        if (request.Path.StartsWith("/api/evolution/", StringComparison.Ordinal))
        {
            if (request.Method != "POST")
            {
                return HttpResponse.Text(405, "Method not allowed.\n", "text/plain");
            }
            return HandleEvolutionCommand(request.Path, request.Body);
        }
        return HttpResponse.Text(404, "Unknown API endpoint.\n", "text/plain");
    }

    private HttpResponse HandleEvolutionCommand(string path, byte[]? body)
    {
        try
        {
            switch (path)
            {
                case "/api/evolution/start":
                    (TargetShape target, GaOptions options) = ParseEvolutionRequest(body);
                    _evolution.Start(target, options);
                    break;
                case "/api/evolution/stop":
                    _evolution.Stop();
                    break;
                case "/api/evolution/reset":
                    _evolution.Reset();
                    break;
                default:
                    return HttpResponse.Text(404, "Unknown API endpoint.\n", "text/plain");
            }
        }
        catch (InvalidOperationException e)
        {
            return HttpResponse.Text(409, $"{e.Message}\n", "text/plain");
        }
        catch (ArgumentException e)
        {
            return HttpResponse.Text(400, $"Invalid evolution request: {e.Message}\n", "text/plain");
        }
        return HttpResponse.Json(WriteEvolutionStatus(_evolution.Snapshot()));
    }

    private static (TargetShape Target, GaOptions Options) ParseEvolutionRequest(byte[]? body)
    {
        if (body == null || body.Length == 0)
        {
            throw new ArgumentException("Missing JSON body.");
        }
        JsonElement root;
        try
        {
            root = JsonDocument.Parse(Encoding.UTF8.GetString(body)).RootElement;
        }
        catch (JsonException e)
        {
            throw new ArgumentException($"Malformed JSON: {e.Message}");
        }
        if (!root.TryGetProperty("target", out JsonElement targetElement)
            || targetElement.ValueKind != JsonValueKind.Object)
        {
            throw new ArgumentException("Missing 'target' property.");
        }
        TargetShape target = ParseTarget(targetElement);
        GaOptions options = new GaOptions();
        options.PopulationSize = GetInt(root, "populationSize", options.PopulationSize);
        options.Generations = GetInt(root, "generations", options.Generations);
        options.GenomeLength = GetInt(root, "genomeLength", options.GenomeLength);
        options.MaxCycles = GetInt(root, "maxCycles", options.MaxCycles);
        options.MaxCells = GetInt(root, "maxCells", options.MaxCells);
        options.MaxDivisions = GetInt(root, "maxDivisions", options.MaxDivisions);
        options.MutationRate = GetDouble(root, "mutationRate", options.MutationRate);
        options.DirectionPerturbation = GetDouble(root, "directionPerturbation", options.DirectionPerturbation);
        options.EliteCount = GetInt(root, "eliteCount", options.EliteCount);
        options.TournamentSize = GetInt(root, "tournamentSize", options.TournamentSize);
        options.BlockedDivisionPenalty = GetDouble(root, "blockedDivisionPenalty", options.BlockedDivisionPenalty);
        options.UnexpressedGenePenalty = GetDouble(root, "unexpressedGenePenalty", options.UnexpressedGenePenalty);
        options.RunawayGrowthPenalty = GetDouble(root, "runawayGrowthPenalty", options.RunawayGrowthPenalty);
        options.Seed = GetInt(root, "seed", options.Seed);
        return (target, options);
    }

    /// <summary>
    /// Reads a target from a request: an explicit point cloud (morphogenesis.
    /// target v1, normalized to [-1, 1]) rescaled by the given scale
    /// (default 10).
    /// </summary>
    private static TargetShape ParseTarget(JsonElement targetElement)
    {
        if (!targetElement.TryGetProperty("points", out JsonElement pointsElement)
            || pointsElement.ValueKind != JsonValueKind.Array)
        {
            throw new ArgumentException("Missing 'points' array (morphogenesis.target v1).");
        }
        string name = targetElement.TryGetProperty("name", out JsonElement nameElement)
            ? nameElement.GetString() ?? "custom"
            : "custom";
        return ReadPointCluster(name, pointsElement)
            .Scaled(GetDouble(targetElement, "scale", DefaultTargetScale));
    }

    private static TargetShape ReadPointCluster(string name, JsonElement pointsElement)
    {
        var points = new List<Vec3>();
        foreach (JsonElement point in pointsElement.EnumerateArray())
        {
            if (point.ValueKind != JsonValueKind.Array || point.GetArrayLength() != 3)
            {
                throw new ArgumentException("Every target point must be an [x, y, z] array.");
            }
            double[] coordinates = new double[3];
            for (int i = 0; i < 3; i++)
            {
                JsonElement coordinate = point[i];
                if (coordinate.ValueKind != JsonValueKind.Number
                    || !coordinate.TryGetDouble(out double value)
                    || !double.IsFinite(value))
                {
                    throw new ArgumentException("Target point coordinates must be finite numbers.");
                }
                coordinates[i] = value;
            }
            points.Add(new Vec3(coordinates[0], coordinates[1], coordinates[2]));
            if (points.Count > MaxTargetPoints)
            {
                throw new ArgumentException($"Too many target points (max {MaxTargetPoints}).");
            }
        }
        return new TargetShape(name, points);
    }

    private static string WriteEvolutionStatus(EvolutionSnapshot snapshot)
    {
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream))
        {
            writer.WriteStartObject();
            writer.WriteString("status", snapshot.Status);
            writer.WriteNumber("generation", snapshot.Generation);
            writer.WriteNumber("totalGenerations", snapshot.TotalGenerations);
            writer.WritePropertyName("bestFitness");
            if (snapshot.BestFitness.HasValue)
            {
                writer.WriteNumberValue(snapshot.BestFitness.Value);
            }
            else
            {
                writer.WriteNullValue();
            }
            writer.WritePropertyName("history");
            writer.WriteStartArray();
            foreach (double fitness in snapshot.History)
            {
                writer.WriteNumberValue(fitness);
            }
            writer.WriteEndArray();
            writer.WritePropertyName("bestGenome");
            if (snapshot.Result != null)
            {
                writer.WriteRawValue(GenomeJson.Serialize(snapshot.Result.BestGenome));
            }
            else
            {
                writer.WriteNullValue();
            }
            writer.WritePropertyName("error");
            if (snapshot.Error != null)
            {
                writer.WriteStringValue(snapshot.Error);
            }
            else
            {
                writer.WriteNullValue();
            }
            writer.WriteEndObject();
        }
        return Encoding.UTF8.GetString(stream.ToArray());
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
        double unexpressedPenalty = GetDouble(root, "unexpressedGenePenalty", Fitness.UnexpressedGenePenalty);
        double runawayPenalty = GetDouble(root, "runawayGrowthPenalty", Fitness.RunawayGrowthPenalty);
        TargetShape? target = null;
        if (root.TryGetProperty("target", out JsonElement targetElement)
            && targetElement.ValueKind == JsonValueKind.Object)
        {
            try
            {
                target = ParseTarget(targetElement);
            }
            catch (ArgumentException e)
            {
                return HttpResponse.Text(400, $"Invalid target: {e.Message}\n", "text/plain");
            }
        }
        SimulationResult result = new Simulation().Run(genome, simulationOptions);
        double? fitness = null;
        if (target != null)
        {
            fitness = Fitness.Evaluate(
                result,
                genome,
                target.Points,
                blockedPenalty,
                unexpressedPenalty,
                runawayPenalty);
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

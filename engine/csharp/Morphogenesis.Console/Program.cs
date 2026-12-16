using System.Text.Json;
using Morphogenesis.Console.Serving;
using Morphogenesis.Core.Evolution;
using Morphogenesis.Core.Genetics;
using Morphogenesis.Core.Geometry;
using Morphogenesis.Core.Simulations;

namespace Morphogenesis.Console;

/// <summary>
/// Command line entry point.
///
///   simulate  develop a genome JSON file and export the cell cluster
///   evolve    search a genome matching a target shape with a genetic algorithm
///   serve     serve the viewer on localhost with the C# engine as its API
///             (development and evolution)
///
/// Examples (run from the repository root):
///   dotnet run --project engine/csharp/Morphogenesis.Console -- simulate --genome samples/genomes/sphere-evolved.json --cycles 40 --out cells.json
///   dotnet run --project engine/csharp/Morphogenesis.Console -- evolve --target samples/targets/sphere.json --scale 10 --out best.json
///   dotnet run --project engine/csharp/Morphogenesis.Console -- serve --port 8080
/// </summary>
public static class Program
{
    public static int Main(string[] args)
    {
        if (args.Length == 0)
        {
            PrintUsage();
            return 1;
        }
        try
        {
            switch (args[0].ToLowerInvariant())
            {
                case "simulate":
                    return RunSimulate(ParseOptions(args.Skip(1)));
                case "evolve":
                    return RunEvolve(ParseOptions(args.Skip(1)));
                case "serve":
                    return RunServe(ParseOptions(args.Skip(1)));
                default:
                    PrintUsage();
                    return 1;
            }
        }
        catch (InvalidGenomeException e)
        {
            System.Console.Error.WriteLine($"Genome error: {e.Message}");
            return 2;
        }
        catch (InvalidTargetException e)
        {
            System.Console.Error.WriteLine($"Target error: {e.Message}");
            return 2;
        }
        catch (Exception e) when (e is ArgumentException or IOException)
        {
            System.Console.Error.WriteLine($"Error: {e.Message}");
            return 2;
        }
    }

    private static int RunSimulate(Dictionary<string, string> options)
    {
        string genomePath = Require(options, "--genome");
        Genome genome = GenomeJson.LoadFile(genomePath);
        var simulationOptions = new SimulationOptions
        {
            MaxCycles = GetInt(options, "--cycles", 48),
            MaxCells = GetInt(options, "--max-cells", 8192)
        };
        SimulationResult result = new Simulation().Run(genome, simulationOptions);
        string outPath = Get(options, "--out", "cells.json");
        WriteCells(result, genome.Name, outPath);

        System.Console.WriteLine($"Genome:    {genome.Name} ({genome.Count} genes)");
        System.Console.WriteLine($"Cycles:    {result.CyclesRun}");
        System.Console.WriteLine($"Cells:     {result.Cells.Count}");
        System.Console.WriteLine($"Blocked:   {result.BlockedDivisions}");
        System.Console.WriteLine($"Cell file: {outPath}");
        return 0;
    }

    private static int RunServe(Dictionary<string, string> options)
    {
        int port = GetInt(options, "--port", 8080);
        string viewerRoot = Get(options, "--root", "viewer");
        string assetsRoot = Get(options, "--assets", Path.Combine(viewerRoot, ".."));
        if (!Directory.Exists(viewerRoot))
        {
            System.Console.Error.WriteLine($"Viewer root not found: {Path.GetFullPath(viewerRoot)} (run from the repository root or pass --root).");
            return 2;
        }
        var router = new ApiRouter(viewerRoot, assetsRoot);
        var server = new HttpServer(port, router.Handle);
        server.Start();
        System.Console.WriteLine($"Morphogenesis viewer served by the C# engine.");
        System.Console.WriteLine($"Open:       http://localhost:{server.Port}/");
        System.Console.WriteLine("Engine API: /api/engine-info, POST /api/simulate, /api/evolution/*");
        System.Console.WriteLine("Press Ctrl+C to stop.");
        Thread.Sleep(Timeout.Infinite);
        return 0;
    }

    private static int RunEvolve(Dictionary<string, string> options)
    {
        string targetPath = Get(options, "--target", "samples/targets/sphere.json");
        double scale = GetDouble(options, "--scale", 10.0);
        TargetShape target = TargetJson.LoadFile(targetPath).Scaled(scale);
        var gaOptions = new GaOptions
        {
            GenomeLength = GetInt(options, "--genes", 24),
            PopulationSize = GetInt(options, "--population", 100),
            Generations = GetInt(options, "--generations", 150),
            MaxCycles = GetInt(options, "--cycles", 48),
            MaxDivisions = GetInt(options, "--max-divisions", 6),
            BlockedDivisionPenalty = GetDouble(options, "--blocked-penalty", 0.8),
            UnexpressedGenePenalty = GetDouble(options, "--unexpressed-penalty", 0.5),
            RunawayGrowthPenalty = GetDouble(options, "--runaway-penalty", 1.0),
            Seed = GetInt(options, "--seed", 1234)
        };
        System.Console.WriteLine($"Evolving {gaOptions.PopulationSize} genomes of {gaOptions.GenomeLength} genes for {gaOptions.Generations} generations...");
        GaResult result = new GeneticAlgorithm(target, gaOptions).Evolve((generation, fitness) =>
        {
            if ((generation + 1) % 10 == 0 || generation == 0)
            {
                System.Console.WriteLine($"  generation {generation + 1,4}: best fitness = {fitness:F4}");
            }
            return false;
        });

        string outPath = Get(options, "--out", "best-genome.json");
        GenomeJson.SaveFile(result.BestGenome, outPath);
        System.Console.WriteLine($"Done. Best fitness: {result.BestFitness:F4} (lower is better)");
        System.Console.WriteLine($"Best genome saved to: {outPath}");
        return 0;
    }

    private static void WriteCells(SimulationResult result, string genomeName, string path)
    {
        string? directory = Path.GetDirectoryName(Path.GetFullPath(path));
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }
        using var stream = new FileStream(path, FileMode.Create);
        using var writer = new Utf8JsonWriter(stream, new JsonWriterOptions { Indented = true });
        writer.WriteStartObject();
        writer.WriteString("format", "morphogenesis.cells");
        writer.WriteNumber("version", 1);
        writer.WriteString("genome", genomeName);
        writer.WriteNumber("cycle", result.CyclesRun);
        writer.WriteNumber("count", result.Cells.Count);
        writer.WritePropertyName("positions");
        writer.WriteStartArray();
        foreach (Cell cell in result.Cells)
        {
            writer.WriteStartArray();
            writer.WriteNumberValue(cell.Position.X);
            writer.WriteNumberValue(cell.Position.Y);
            writer.WriteNumberValue(cell.Position.Z);
            writer.WriteEndArray();
        }
        writer.WriteEndArray();
        writer.WriteEndObject();
    }

    private static Dictionary<string, string> ParseOptions(IEnumerable<string> args)
    {
        var options = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        string? key = null;
        foreach (string arg in args)
        {
            if (arg.StartsWith("--", StringComparison.Ordinal))
            {
                key = arg;
                options[key] = "";
            }
            else if (key != null)
            {
                options[key] = arg;
                key = null;
            }
        }
        return options;
    }

    private static string Get(Dictionary<string, string> options, string key, string fallback)
    {
        return options.TryGetValue(key, out string? value) && !string.IsNullOrEmpty(value) ? value : fallback;
    }

    private static string Require(Dictionary<string, string> options, string key)
    {
        if (!options.TryGetValue(key, out string? value) || string.IsNullOrEmpty(value))
        {
            throw new ArgumentException($"Missing required option {key}.");
        }
        return value;
    }

    private static int GetInt(Dictionary<string, string> options, string key, int fallback)
    {
        return options.TryGetValue(key, out string? value) && int.TryParse(value, out int parsed) ? parsed : fallback;
    }

    private static double GetDouble(Dictionary<string, string> options, string key, double fallback)
    {
        return options.TryGetValue(key, out string? value) && double.TryParse(value, out double parsed) ? parsed : fallback;
    }

    private static void PrintUsage()
    {
        System.Console.WriteLine("""
            Morphogenesis - cell division organism simulator

            Usage:
              simulate --genome <file.json> [--cycles N] [--max-cells N] [--out cells.json]
              evolve   --target <target.json> [--scale S] [--genes N] [--population N]
                       [--generations N] [--seed N] [--out best-genome.json]
              serve    [--port 8080] [--root viewer] [--assets .]

            evolve --target is a morphogenesis.target v1 JSON file (see
            samples/targets/), normalized to [-1, 1] and grown at --scale.
            """);
    }
}

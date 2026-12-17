using System.Net.Http;
using System.Text;
using System.Text.Json;
using Morphogenesis.Console.Serving;
using Xunit;

namespace Morphogenesis.Tests;

public class ServerTests
{
    private static HttpResponse HandleApi(string method, string path, string? body = null)
    {
        var router = new ApiRouter("viewer", "engine");
        return Send(router, method, path, body);
    }

    /*
     * Stateful endpoints (/api/evolution/*) hold their state in the router,
     * so tests must reuse one router instance across their calls.
     */
    private static HttpResponse Send(ApiRouter router, string method, string path, string? body = null)
    {
        return router.Handle(new HttpRequest
        {
            Method = method,
            Path = path,
            Body = body == null ? null : Encoding.UTF8.GetBytes(body)
        });
    }

    [Fact]
    public void EngineInfoIdentifiesTheCsharpEngine()
    {
        HttpResponse response = HandleApi("GET", "/api/engine-info", null);

        Assert.Equal(200, response.StatusCode);
        Assert.Contains("\"engine\":\"csharp\"", Encoding.UTF8.GetString(response.Body));
    }

    [Fact]
    public void SimulateDevelopsAGenomeAndScoresTheTarget()
    {
        string body = """
            {
                "genome": {
                    "format": "morphogenesis.genome",
                    "version": 1,
                    "name": "chain",
                    "cellSpacing": 1.0,
                    "genes": [
                        { "direction": [1, 0, 0], "startIndex": 1, "divisions": 1 },
                        { "direction": [1, 0, 0], "startIndex": 2, "divisions": 1 },
                        { "direction": [1, 0, 0], "startIndex": 2, "divisions": 0 }
                    ]
                },
                "maxCycles": 5,
                "maxCells": 8192,
                "blockedDivisionPenalty": 0.8,
                "unexpressedGenePenalty": 0.5,
                "runawayGrowthPenalty": 1.0,
                "target": {
                    "name": "sphere",
                    "points": [[0, 0, 3], [3, 0, 0], [0, 3, 0], [0, 0, -3], [-3, 0, 0], [0, -3, 0]],
                    "scale": 1
                }
            }
            """;

        HttpResponse response = HandleApi("POST", "/api/simulate", body);

        Assert.Equal(200, response.StatusCode);
        using var document = JsonDocument.Parse(Encoding.UTF8.GetString(response.Body));
        JsonElement root = document.RootElement;
        Assert.Equal(4, root.GetProperty("cells").GetArrayLength());
        Assert.Equal(3, root.GetProperty("cyclesRun").GetInt32());
        Assert.True(root.GetProperty("stoppedNaturally").GetBoolean());
        Assert.Equal(3, root.GetProperty("expressedGenes").GetInt32());
        Assert.True(root.GetProperty("fitness").GetDouble() > 0.0);
    }

    [Fact]
    public void SimulateWithoutTargetReturnsNullFitness()
    {
        string body = """
            {
                "genome": {
                    "format": "morphogenesis.genome",
                    "version": 1,
                    "name": "chain",
                    "cellSpacing": 1.0,
                    "genes": [
                        { "direction": [1, 0, 0], "startIndex": 0, "divisions": 0 }
                    ]
                },
                "maxCycles": 3
            }
            """;

        HttpResponse response = HandleApi("POST", "/api/simulate", body);

        Assert.Equal(200, response.StatusCode);
        using var document = JsonDocument.Parse(Encoding.UTF8.GetString(response.Body));
        Assert.Equal(JsonValueKind.Null, document.RootElement.GetProperty("fitness").ValueKind);
    }

    [Fact]
    public void SimulateRejectsAnInvalidGenome()
    {
        string body = "{\"genome\":{\"format\":\"morphogenesis.genome\",\"version\":1,\"genes\":[]}}";

        HttpResponse response = HandleApi("POST", "/api/simulate", body);

        Assert.Equal(400, response.StatusCode);
    }

    [Fact]
    public void UnknownApiEndpointIsNotFound()
    {
        Assert.Equal(404, HandleApi("GET", "/api/unknown", null).StatusCode);
        Assert.Equal(405, HandleApi("POST", "/api/engine-info", "{}").StatusCode);
    }

    [Fact]
    public void SimulateAcceptsAPointCloudTargetWithScale()
    {
        string body = """
            {
                "genome": {
                    "format": "morphogenesis.genome",
                    "version": 1,
                    "name": "chain",
                    "cellSpacing": 1.0,
                    "genes": [
                        { "direction": [1, 0, 0], "startIndex": 1, "divisions": 1 },
                        { "direction": [1, 0, 0], "startIndex": 2, "divisions": 1 },
                        { "direction": [1, 0, 0], "startIndex": 2, "divisions": 0 }
                    ]
                },
                "maxCycles": 5,
                "target": {
                    "name": "my-line",
                    "points": [[0, 0, 0], [1, 0, 0], [2, 0, 0]],
                    "scale": 1
                }
            }
            """;

        HttpResponse response = HandleApi("POST", "/api/simulate", body);

        Assert.Equal(200, response.StatusCode);
        string json = Encoding.UTF8.GetString(response.Body);
        Assert.Contains("\"fitness\":", json);
        Assert.DoesNotContain("\"fitness\":null", json);
    }

    [Fact]
    public void SimulateRejectsAnInvalidPointCloudTarget()
    {
        string genome = """
            {
                "format": "morphogenesis.genome",
                "version": 1,
                "name": "chain",
                "cellSpacing": 1.0,
                "genes": [{ "direction": [1, 0, 0], "startIndex": 0, "divisions": 0 }]
            }
            """;
        Assert.Equal(400, HandleApi("POST", "/api/simulate", $"{{ \"genome\": {genome}, \"target\": {{ \"points\": [[0, 0]] }} }}").StatusCode);
        Assert.Equal(400, HandleApi("POST", "/api/simulate", $"{{ \"genome\": {genome}, \"target\": {{ \"points\": [] }} }}").StatusCode);
        Assert.Equal(400, HandleApi("POST", "/api/simulate", $"{{ \"genome\": {genome}, \"target\": {{ \"points\": [[0, 0, \"x\"]] }} }}").StatusCode);
        Assert.Equal(400, HandleApi("POST", "/api/simulate", $"{{ \"genome\": {genome}, \"target\": {{ \"points\": [[0, 0, 0]], \"scale\": -1 }} }}").StatusCode);
        Assert.Equal(400, HandleApi("POST", "/api/simulate", $"{{ \"genome\": {genome}, \"target\": {{ \"shape\": \"sphere\", \"size\": 3 }} }}").StatusCode);
    }

    [Fact]
    public void EvolutionAcceptsAPointCloudTarget()
    {
        string body = """
            {
                "target": {
                    "name": "my-line",
                    "points": [[0, 0, 0], [1, 0, 0]],
                    "scale": 1
                },
                "populationSize": 6,
                "generations": 2,
                "genomeLength": 3,
                "maxCycles": 6,
                "maxCells": 100,
                "seed": 5
            }
            """;

        var router = new ApiRouter("viewer", "engine");
        Assert.Equal(200, Send(router, "POST", "/api/evolution/start", body).StatusCode);
        Send(router, "POST", "/api/evolution/stop");
        int attempts = 0;
        while (attempts < 500)
        {
            HttpResponse status = Send(router, "GET", "/api/evolution/status");
            string json = Encoding.UTF8.GetString(status.Body);
            if (json.Contains("\"status\":\"finished\"") || json.Contains("\"status\":\"stopped\""))
            {
                Assert.True(true);
                return;
            }
            Thread.Sleep(20);
            attempts++;
        }
        Assert.Fail("Evolution did not finish after a point-cloud target start.");
    }

    [Fact]
    public async Task ServerServesApiAndStaticFilesOverTcp()
    {
        string root = Path.Combine(Path.GetTempPath(), "morphogenesis-server-tests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path.Combine(root, "viewer"));
        Directory.CreateDirectory(Path.Combine(root, "engine", "js"));
        File.WriteAllText(Path.Combine(root, "viewer", "index.html"), "<html><body>viewer placeholder</body></html>");
        File.WriteAllText(Path.Combine(root, "engine", "js", "probe.js"), "// probe");
        try
        {
            var router = new ApiRouter(Path.Combine(root, "viewer"), root);
            var server = new HttpServer(0, router.Handle);
            server.Start();
            using var client = new HttpClient();
            string info = await client.GetStringAsync($"http://localhost:{server.Port}/api/engine-info");
            Assert.Contains("\"engine\":\"csharp\"", info);
            string index = await client.GetStringAsync($"http://localhost:{server.Port}/");
            Assert.Contains("viewer placeholder", index);
            string probe = await client.GetStringAsync($"http://localhost:{server.Port}/engine/js/probe.js");
            Assert.Contains("probe", probe);
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }
}

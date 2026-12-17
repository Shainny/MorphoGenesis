using System.Text;
using System.Text.Json;
using Morphogenesis.Console.Serving;
using Xunit;

namespace Morphogenesis.Tests;

public class EvolutionServerTests
{
    private readonly ApiRouter _router = new("viewer", "engine");

    private HttpResponse Send(string method, string path, string? body = null)
    {
        return _router.Handle(new HttpRequest
        {
            Method = method,
            Path = path,
            Body = body == null ? null : Encoding.UTF8.GetBytes(body)
        });
    }

    private static JsonElement StatusBody(HttpResponse response)
    {
        Assert.Equal(200, response.StatusCode);
        using JsonDocument document = JsonDocument.Parse(Encoding.UTF8.GetString(response.Body));
        return document.RootElement.Clone();
    }

    private JsonElement WaitForStatus(Func<JsonElement, bool> predicate)
    {
        DateTime deadline = DateTime.UtcNow.AddSeconds(30);
        while (DateTime.UtcNow < deadline)
        {
            JsonElement status = StatusBody(Send("GET", "/api/evolution/status"));
            if (predicate(status))
            {
                return status;
            }
            Thread.Sleep(20);
        }
        throw new TimeoutException("Evolution status did not reach the expected state.");
    }

    private static string StartBody(int generations, int population = 8, int genomeLength = 4)
    {
        return $$"""
            {
              "target": {
                "name": "line",
                "points": [[0, 0, 0], [1, 0, 0], [2, 0, 0], [0, 1, 0], [1, 1, 0]],
                "scale": 3
              },
              "populationSize": {{population}},
              "generations": {{generations}},
              "genomeLength": {{genomeLength}},
              "maxCycles": 12,
              "maxCells": 200,
              "maxDivisions": 4,
              "mutationRate": 0.3,
              "directionPerturbation": 0.5,
              "eliteCount": 2,
              "tournamentSize": 3,
              "blockedDivisionPenalty": 0.8,
              "unexpressedGenePenalty": 0.5,
              "runawayGrowthPenalty": 1.0,
              "seed": 7
            }
            """;
    }

    [Fact]
    public void StatusIsIdleBeforeAnyEvolution()
    {
        JsonElement status = StatusBody(Send("GET", "/api/evolution/status"));

        Assert.Equal("idle", status.GetProperty("status").GetString());
        Assert.Equal(0, status.GetProperty("generation").GetInt32());
        Assert.Equal(0, status.GetProperty("history").GetArrayLength());
        Assert.Equal(JsonValueKind.Null, status.GetProperty("bestGenome").ValueKind);
    }

    [Fact]
    public void StartRunsTheEvolutionToCompletion()
    {
        HttpResponse response = Send("POST", "/api/evolution/start", StartBody(generations: 2));

        Assert.Equal(200, response.StatusCode);
        JsonElement status = WaitForStatus(s => s.GetProperty("status").GetString() != "running");
        Assert.Equal("finished", status.GetProperty("status").GetString());
        Assert.Equal(2, status.GetProperty("generation").GetInt32());
        Assert.Equal(2, status.GetProperty("totalGenerations").GetInt32());
        Assert.Equal(2, status.GetProperty("history").GetArrayLength());
        Assert.True(status.GetProperty("bestFitness").GetDouble() < double.MaxValue);
        Assert.Equal(
            "morphogenesis.genome",
            status.GetProperty("bestGenome").GetProperty("format").GetString());
        Assert.True(status.GetProperty("bestGenome").GetProperty("genes").GetArrayLength() > 0);
    }

    [Fact]
    public void StartRejectsARunWhileOneIsActive()
    {
        HttpResponse conflict = Send("POST", "/api/evolution/start", StartBody(generations: 100));
        int attempts = 0;
        while (conflict.StatusCode != 409 && attempts < 20)
        {
            Send("POST", "/api/evolution/stop");
            WaitForStatus(s => s.GetProperty("status").GetString() != "running");
            Send("POST", "/api/evolution/start", StartBody(generations: 100));
            conflict = Send("POST", "/api/evolution/start", StartBody(generations: 100));
            attempts++;
        }
        Assert.Equal(409, conflict.StatusCode);
        Send("POST", "/api/evolution/stop");
        WaitForStatus(s => s.GetProperty("status").GetString() != "running");
    }

    [Fact]
    public void StopHaltsTheRunAndKeepsTheBestGenome()
    {
        Assert.Equal(200, Send("POST", "/api/evolution/start", StartBody(generations: 200, population: 40)).StatusCode);

        Send("POST", "/api/evolution/stop");
        JsonElement status = WaitForStatus(s => s.GetProperty("status").GetString() != "running");

        Assert.Equal("stopped", status.GetProperty("status").GetString());
        Assert.True(status.GetProperty("generation").GetInt32() < 200);
        Assert.Equal(
            "morphogenesis.genome",
            status.GetProperty("bestGenome").GetProperty("format").GetString());
    }

    [Fact]
    public void ResetClearsTheLastRun()
    {
        Assert.Equal(200, Send("POST", "/api/evolution/start", StartBody(generations: 2)).StatusCode);
        WaitForStatus(s => s.GetProperty("status").GetString() == "finished");

        JsonElement reset = StatusBody(Send("POST", "/api/evolution/reset"));

        Assert.Equal("idle", reset.GetProperty("status").GetString());
        Assert.Equal(0, reset.GetProperty("history").GetArrayLength());
        Assert.Equal(JsonValueKind.Null, reset.GetProperty("bestGenome").ValueKind);
    }

    [Fact]
    public void ResetIsRejectedWhileAnEvolutionIsRunning()
    {
        HttpResponse conflict = Send("POST", "/api/evolution/reset");
        int attempts = 0;
        while (conflict.StatusCode != 409 && attempts < 20)
        {
            Send("POST", "/api/evolution/stop");
            WaitForStatus(s => s.GetProperty("status").GetString() != "running");
            Send("POST", "/api/evolution/start", StartBody(generations: 100));
            conflict = Send("POST", "/api/evolution/reset");
            attempts++;
        }
        Assert.Equal(409, conflict.StatusCode);
        Send("POST", "/api/evolution/stop");
        WaitForStatus(s => s.GetProperty("status").GetString() != "running");
    }

    [Fact]
    public void StartRejectsAnInvalidRequest()
    {
        Assert.Equal(400, Send("POST", "/api/evolution/start", null).StatusCode);
        Assert.Equal(400, Send("POST", "/api/evolution/start", "not json").StatusCode);
        Assert.Equal(400, Send("POST", "/api/evolution/start", "{ \"populationSize\": 8 }").StatusCode);
        Assert.Equal(
            400,
            Send("POST", "/api/evolution/start", StartBody(generations: 2).Replace("points", "shape")).StatusCode);
        Assert.Equal(
            400,
            Send("POST", "/api/evolution/start", StartBody(generations: 2).Replace("\"scale\": 3", "\"scale\": -1")).StatusCode);
    }

    [Fact]
    public void EvolutionEndpointsRejectWrongMethodsAndUnknownPaths()
    {
        Assert.Equal(405, Send("POST", "/api/evolution/status", null).StatusCode);
        Assert.Equal(405, Send("GET", "/api/evolution/stop").StatusCode);
        Assert.Equal(404, Send("POST", "/api/evolution/nope", "{}").StatusCode);
    }
}

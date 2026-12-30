using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using ArjenRuokaApuri.Api.Services;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace ArjenRuokaApuri.Tests;

public sealed class PendingActionApprovalTests : IDisposable
{
    private readonly string _tempDir;
    private readonly string _appDbPath;

    public PendingActionApprovalTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), $"arjen-ruoka-approval-tests-{Guid.NewGuid():N}");
        Directory.CreateDirectory(_tempDir);
        _appDbPath = Path.Combine(_tempDir, "ruokaapuri-approval.db");
    }

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        try
        {
            if (Directory.Exists(_tempDir))
            {
                Directory.Delete(_tempDir, recursive: true);
            }
        }
        catch (IOException)
        {
            // Windows saattaa vapauttaa SQLite-kahvan hetken viiveellä
        }
    }

    [Fact]
    public async Task PendingAndRejectedDeleteAction_DoesNotModifySavedMeals()
    {
        await using var factory = CreateFactory();
        using var client = factory.CreateClient();

        var mealId = await CreateSampleMealAsync(client, "Kuvitteellinen makaronilaatikko");
        var proposal = await ProposeDeleteMealAsync(client, mealId);

        Assert.Equal("pending", proposal.GetProperty("status").GetString());
        Assert.Equal(mealId, proposal.GetProperty("targetMealId").GetInt32());
        Assert.False(string.IsNullOrWhiteSpace(proposal.GetProperty("title").GetString()));
        Assert.False(string.IsNullOrWhiteSpace(proposal.GetProperty("summary").GetString()));
        Assert.False(string.IsNullOrWhiteSpace(proposal.GetProperty("consequence").GetString()));
        Assert.False(string.IsNullOrWhiteSpace(proposal.GetProperty("contentHash").GetString()));
        Assert.False(string.IsNullOrWhiteSpace(proposal.GetProperty("idempotencyKey").GetString()));

        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync($"/api/meals/{mealId}")).StatusCode);

        var actionId = proposal.GetProperty("id").GetString()!;
        var contentHash = proposal.GetProperty("contentHash").GetString()!;

        var rejectResponse = await client.PostAsync($"/api/pending-actions/{actionId}/reject", null);
        Assert.Equal(HttpStatusCode.OK, rejectResponse.StatusCode);
        using (var rejectedDoc = JsonDocument.Parse(await rejectResponse.Content.ReadAsStringAsync()))
        {
            Assert.Equal("rejected", rejectedDoc.RootElement.GetProperty("status").GetString());
        }

        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync($"/api/meals/{mealId}")).StatusCode);

        var approveAfterReject = await client.PostAsJsonAsync($"/api/pending-actions/{actionId}/approve", new
        {
            expectedContentHash = contentHash
        });
        Assert.Equal(HttpStatusCode.Conflict, approveAfterReject.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync($"/api/meals/{mealId}")).StatusCode);
    }

    [Fact]
    public async Task ExpiredDeleteAction_ReturnsConflictAndDoesNotModifySavedMeals()
    {
        var clock = new AdjustableTimeProvider(new DateTimeOffset(2026, 12, 30, 12, 0, 0, TimeSpan.Zero));
        await using var factory = CreateFactory(timeProvider: clock);
        using var client = factory.CreateClient();

        var mealId = await CreateSampleMealAsync(client, "Vanhentuvan poiston testiateria");
        var proposal = await ProposeDeleteMealAsync(client, mealId);
        var actionId = proposal.GetProperty("id").GetString()!;
        var contentHash = proposal.GetProperty("contentHash").GetString()!;

        clock.Advance(TimeSpan.FromMinutes(16));

        var approveResponse = await client.PostAsJsonAsync($"/api/pending-actions/{actionId}/approve", new
        {
            expectedContentHash = contentHash
        });
        Assert.Equal(HttpStatusCode.Conflict, approveResponse.StatusCode);
        Assert.Contains("expired", await approveResponse.Content.ReadAsStringAsync(), StringComparison.OrdinalIgnoreCase);

        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync($"/api/meals/{mealId}")).StatusCode);
    }

    [Fact]
    public async Task ChangedMealContentOrWrongHash_ReturnsConflictAndDoesNotDeleteMeal()
    {
        await using var factory = CreateFactory();
        using var client = factory.CreateClient();

        var mealId = await CreateSampleMealAsync(client, "Muutettava testiateria");
        var proposal = await ProposeDeleteMealAsync(client, mealId);
        var actionId = proposal.GetProperty("id").GetString()!;
        var originalHash = proposal.GetProperty("contentHash").GetString()!;

        var wrongHashResponse = await client.PostAsJsonAsync($"/api/pending-actions/{actionId}/approve", new
        {
            expectedContentHash = "0000000000000000000000000000000000000000000000000000000000000000"
        });
        Assert.Equal(HttpStatusCode.Conflict, wrongHashResponse.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync($"/api/meals/{mealId}")).StatusCode);

        var updateResponse = await client.PutAsJsonAsync($"/api/meals/{mealId}", new
        {
            title = "Muutettu otsikko ehdotuksen jälkeen",
            ingredients = new[] { "pasta", "tomaattikastike" },
            servings = 4,
            notes = "Uusi sisältö"
        });
        Assert.Equal(HttpStatusCode.OK, updateResponse.StatusCode);

        var approveStaleResponse = await client.PostAsJsonAsync($"/api/pending-actions/{actionId}/approve", new
        {
            expectedContentHash = originalHash
        });
        Assert.Equal(HttpStatusCode.Conflict, approveStaleResponse.StatusCode);
        Assert.Contains("content_changed", await approveStaleResponse.Content.ReadAsStringAsync(), StringComparison.OrdinalIgnoreCase);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync($"/api/meals/{mealId}")).StatusCode);
    }

    [Fact]
    public async Task RepeatedAndConcurrentApprovals_ExecuteDeleteExactlyOnce()
    {
        await using var factory = CreateFactory();
        using var client1 = factory.CreateClient();
        using var client2 = factory.CreateClient();

        var mealId = await CreateSampleMealAsync(client1, "Rinnakkaistestin testiateria");
        var proposal = await ProposeDeleteMealAsync(client1, mealId);
        var actionId = proposal.GetProperty("id").GetString()!;
        var contentHash = proposal.GetProperty("contentHash").GetString()!;

        var task1 = client1.PostAsJsonAsync($"/api/pending-actions/{actionId}/approve", new
        {
            expectedContentHash = contentHash
        });
        var task2 = client2.PostAsJsonAsync($"/api/pending-actions/{actionId}/approve", new
        {
            expectedContentHash = contentHash
        });

        var responses = await Task.WhenAll(task1, task2);
        var statusCodes = responses.Select(r => r.StatusCode).OrderBy(c => (int)c).ToList();

        Assert.Equal([HttpStatusCode.OK, HttpStatusCode.Conflict], statusCodes);

        var thirdResponse = await client1.PostAsJsonAsync($"/api/pending-actions/{actionId}/approve", new
        {
            expectedContentHash = contentHash
        });
        Assert.Equal(HttpStatusCode.Conflict, thirdResponse.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client1.GetAsync($"/api/meals/{mealId}")).StatusCode);
    }

    [Fact]
    public async Task ExternalAction_FailureBetweenExecutionAndStatusCommit_ReconcilesIdempotentlyWithoutDuplicateCall()
    {
        var adapter = new CountingMockExternalAdapter();
        var hook = new FailOnceCommitHook();
        await using var factory = CreateFactory(externalAdapter: adapter, testHook: hook);
        using var client = factory.CreateClient();

        var shareResponse = await client.PostAsJsonAsync("/api/pending-actions/mock-share", new
        {
            recipient = "kuvitteellinen-perhe@example.invalid",
            summary = "Viikon 1 kuvitteellinen arkiruokalista"
        });
        Assert.Equal(HttpStatusCode.Created, shareResponse.StatusCode);
        using var proposalDoc = JsonDocument.Parse(await shareResponse.Content.ReadAsStringAsync());
        var actionId = proposalDoc.RootElement.GetProperty("id").GetString()!;
        var contentHash = proposalDoc.RootElement.GetProperty("contentHash").GetString()!;

        var firstApprove = await client.PostAsJsonAsync($"/api/pending-actions/{actionId}/approve", new
        {
            expectedContentHash = contentHash
        });
        Assert.Equal(HttpStatusCode.InternalServerError, firstApprove.StatusCode);
        Assert.Equal(1, adapter.ExecutionCount);

        var getMidState = await client.GetAsync($"/api/pending-actions/{actionId}");
        using (var midDoc = JsonDocument.Parse(await getMidState.Content.ReadAsStringAsync()))
        {
            Assert.Equal("executing", midDoc.RootElement.GetProperty("status").GetString());
        }

        var retryApprove = await client.PostAsJsonAsync($"/api/pending-actions/{actionId}/approve", new
        {
            expectedContentHash = contentHash
        });
        Assert.Equal(HttpStatusCode.Conflict, retryApprove.StatusCode);
        Assert.Equal(1, adapter.ExecutionCount);

        var reconcileResponse = await client.PostAsync($"/api/pending-actions/{actionId}/reconcile", null);
        Assert.Equal(HttpStatusCode.OK, reconcileResponse.StatusCode);
        using (var reconciledDoc = JsonDocument.Parse(await reconcileResponse.Content.ReadAsStringAsync()))
        {
            Assert.Equal("completed", reconciledDoc.RootElement.GetProperty("status").GetString());
        }
        Assert.Equal(1, adapter.ExecutionCount);
    }

    [Fact]
    public async Task EndToEndApprovalFlow_ProposeRejectThenProposeAndRapidDoubleApprove_VerifiesStoredStateAfterEveryStep()
    {
        await using var factory = CreateFactory();
        using var client = factory.CreateClient();

        var mealId = await CreateSampleMealAsync(client, "E2E hyväksyntätestin ateria");

        var firstProposal = await ProposeDeleteMealAsync(client, mealId);
        var firstId = firstProposal.GetProperty("id").GetString()!;
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync($"/api/meals/{mealId}")).StatusCode);

        var rejectFirst = await client.PostAsync($"/api/pending-actions/{firstId}/reject", null);
        Assert.Equal(HttpStatusCode.OK, rejectFirst.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync($"/api/meals/{mealId}")).StatusCode);

        var secondProposal = await ProposeDeleteMealAsync(client, mealId);
        var secondId = secondProposal.GetProperty("id").GetString()!;
        var secondHash = secondProposal.GetProperty("contentHash").GetString()!;
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync($"/api/meals/{mealId}")).StatusCode);

        var firstClick = client.PostAsJsonAsync($"/api/pending-actions/{secondId}/approve", new
        {
            expectedContentHash = secondHash
        });
        var secondClick = client.PostAsJsonAsync($"/api/pending-actions/{secondId}/approve", new
        {
            expectedContentHash = secondHash
        });
        var clicks = await Task.WhenAll(firstClick, secondClick);
        Assert.Equal([HttpStatusCode.OK, HttpStatusCode.Conflict], clicks.Select(r => r.StatusCode).OrderBy(c => (int)c).ToList());

        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/api/meals/{mealId}")).StatusCode);
        var getFinal = await client.GetAsync($"/api/pending-actions/{secondId}");
        using var finalDoc = JsonDocument.Parse(await getFinal.Content.ReadAsStringAsync());
        Assert.Equal("completed", finalDoc.RootElement.GetProperty("status").GetString());
    }

    private WebApplicationFactory<Program> CreateFactory(
        TimeProvider? timeProvider = null,
        IExternalActionAdapter? externalAdapter = null,
        IPendingActionTestHook? testHook = null) =>
        new WebApplicationFactory<Program>()
            .WithWebHostBuilder(builder =>
            {
                builder.UseEnvironment("Development");
                builder.UseSetting("ConnectionStrings:DefaultConnection", $"Data Source={_appDbPath}");
                builder.ConfigureServices(services =>
                {
                    if (timeProvider is not null)
                    {
                        services.RemoveAll<TimeProvider>();
                        services.AddSingleton(timeProvider);
                    }

                    if (externalAdapter is not null)
                    {
                        services.RemoveAll<IExternalActionAdapter>();
                        services.AddSingleton(externalAdapter);
                    }

                    if (testHook is not null)
                    {
                        services.RemoveAll<IPendingActionTestHook>();
                        services.AddSingleton(testHook);
                    }
                });
            });

    private static async Task<int> CreateSampleMealAsync(HttpClient client, string title)
    {
        var create = await client.PostAsJsonAsync("/api/meals", new
        {
            title,
            ingredients = new[] { "makaroni", "maito" },
            servings = 4,
            notes = "Kuvitteellinen testitietue"
        });
        Assert.Equal(HttpStatusCode.Created, create.StatusCode);
        using var doc = JsonDocument.Parse(await create.Content.ReadAsStringAsync());
        return doc.RootElement.GetProperty("id").GetInt32();
    }

    private static async Task<JsonElement> ProposeDeleteMealAsync(HttpClient client, int mealId)
    {
        var response = await client.PostAsJsonAsync("/api/pending-actions/delete-meal", new
        {
            mealId
        });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return doc.RootElement.Clone();
    }

    private sealed class AdjustableTimeProvider(DateTimeOffset start) : TimeProvider
    {
        private DateTimeOffset _now = start;
        public override DateTimeOffset GetUtcNow() => _now;
        public void Advance(TimeSpan delta) => _now = _now.Add(delta);
    }

    private sealed class CountingMockExternalAdapter : IExternalActionAdapter
    {
        private readonly HashSet<string> _completedKeys = new(StringComparer.Ordinal);
        public int ExecutionCount { get; private set; }

        public Task ExecuteAsync(string idempotencyKey, string payloadJson, CancellationToken ct = default)
        {
            if (_completedKeys.Add(idempotencyKey))
            {
                ExecutionCount++;
            }

            return Task.CompletedTask;
        }

        public Task<ExternalExecutionStatus> GetExecutionStatusAsync(string idempotencyKey, CancellationToken ct = default) =>
            Task.FromResult(_completedKeys.Contains(idempotencyKey)
                ? ExternalExecutionStatus.Completed
                : ExternalExecutionStatus.NotExecuted);
    }

    private sealed class FailOnceCommitHook : IPendingActionTestHook
    {
        private bool _failedOnce;

        public void BeforeExternalCompletionCommit(string actionId)
        {
            if (!_failedOnce)
            {
                _failedOnce = true;
                throw new InvalidOperationException("Simuloitu katkos ulkoisen kutsun ja tilakirjauksen välissä.");
            }
        }
    }
}

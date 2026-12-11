using System.Net;
using System.Text;
using System.Text.Json;
using SiteGuard.Desktop.Services;
using SiteGuard.Domain.Entities;

namespace SiteGuard.Tests;

public class ApiAlertServiceTests
{
    [Fact]
    public async Task PendingAlertsReadAllPagesAndNormalizeBackendValues()
    {
        var requestedPages = new List<string>();
        using var client = CreateClient(request =>
        {
            var query = request.RequestUri!.Query;
            requestedPages.Add(query);
            var eventId = query == "?page=1" ? "CV-001" : "CV-002";

            return Task.FromResult(Response(HttpStatusCode.OK, $$"""
                {
                    "data": [{
                        "external_event_id": "{{eventId}}",
                        "zone_name": null,
                        "detected_at": "2026-12-11T07:00:00.000000Z",
                        "status": "pending"
                    }],
                    "last_page": 2
                }
                """));
        });

        var alerts = await new ApiAlertService(client).GetPendingAlertsAsync();

        Assert.Equal(new[] { "?page=1", "?page=2" }, requestedPages);
        Assert.Equal(new[] { "CV-001", "CV-002" }, alerts.Select(alert => alert.ExternalEventId));
        Assert.All(alerts, alert =>
        {
            Assert.Equal(string.Empty, alert.ZoneName);
            Assert.Equal(AlertStatus.Pending, alert.Status);
            Assert.Equal(new DateTime(2026, 12, 11, 7, 0, 0, DateTimeKind.Utc).ToLocalTime(), alert.DetectedAt);
        });
    }

    [Fact]
    public async Task ResolutionSendsLaravelFieldsAndSurfacesValidationErrors()
    {
        using var client = CreateClient(async request =>
        {
            Assert.Equal(HttpMethod.Post, request.Method);
            Assert.Equal("/api/v1/alerts/31/resolve", request.RequestUri!.AbsolutePath);
            using var body = JsonDocument.Parse(await request.Content!.ReadAsStringAsync());
            Assert.Equal("Officer Reyes", body.RootElement.GetProperty("officer_name").GetString());
            Assert.True(body.RootElement.GetProperty("is_false_positive").GetBoolean());

            return Response(HttpStatusCode.UnprocessableEntity, """
                {"message":"Validation failed.","errors":{"remarks":["The remarks field is required."]}}
                """);
        });

        var result = await new ApiAlertService(client)
            .ResolveAlertTransactionAsync(31, "Officer Reyes", "False Positive", "", isFalsePositive: true);

        Assert.False(result.Success);
        Assert.Equal("The remarks field is required.", result.Message);
    }

    private static HttpClient CreateClient(Func<HttpRequestMessage, Task<HttpResponseMessage>> respond) =>
        new(new TestHandler(respond)) { BaseAddress = new Uri("http://127.0.0.1:8000/api/v1/") };

    private static HttpResponseMessage Response(HttpStatusCode status, string json) =>
        new(status) { Content = new StringContent(json, Encoding.UTF8, "application/json") };

    private sealed class TestHandler(Func<HttpRequestMessage, Task<HttpResponseMessage>> respond) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            respond(request);
    }
}

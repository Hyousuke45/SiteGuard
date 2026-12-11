using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.Tasks;
using SiteGuard.Application.Interfaces;
using SiteGuard.Application.Services;
using SiteGuard.Domain.Entities;

namespace SiteGuard.Desktop.Services;

public sealed class ApiAlertService(HttpClient client) : IAlertService
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        Converters = { new JsonStringEnumConverter<AlertStatus>(JsonNamingPolicy.SnakeCaseLower, false) }
    };

    public async Task<List<SafetyAlert>> GetPendingAlertsAsync()
    {
        var alerts = await GetAllPagesAsync<SafetyAlert>("alerts").ConfigureAwait(false);
        alerts.ForEach(NormalizeAlert);
        return alerts;
    }

    public async Task<List<IncidentActionLog>> GetActionHistoryAsync()
    {
        var history = await GetAllPagesAsync<IncidentActionLog>("action-history").ConfigureAwait(false);
        foreach (var action in history)
        {
            NormalizeAlert(action.SafetyAlert);
            action.ResolvedAt = action.ResolvedAt.ToLocalTime();
        }

        return history;
    }

    public async Task<List<AppNotification>> GetNotificationsAsync()
    {
        var notifications = await GetAllPagesAsync<AppNotification>("notifications").ConfigureAwait(false);
        foreach (var notification in notifications)
        {
            NormalizeAlert(notification.SafetyAlert);
            notification.CreatedAt = notification.CreatedAt.ToLocalTime();
        }

        return notifications;
    }

    public async Task<AppSetting> GetSettingsAsync()
    {
        var settings = await GetAsync<ApiData<AppSetting>>("settings").ConfigureAwait(false);
        return settings.Data;
    }

    public Task<ServiceResult> UpdateSettingsAsync(AppSetting updated) =>
        SendActionAsync(HttpMethod.Put, "settings", new
        {
            updated.VideoStorageDirectory,
            updated.ActiveOfficerName,
            updated.MinConfidenceThreshold
        }, "System settings saved.");

    public Task<ServiceResult> IngestCvAlertAsync(SafetyAlert alert, bool verifyFileExists = true)
    {
        if (verifyFileExists && !File.Exists(alert.SnapshotVideoPath))
            return Task.FromResult(new ServiceResult(false, "Snapshot video was not found on this computer."));

        return SendActionAsync(HttpMethod.Post, "alerts", new
        {
            alert.ExternalEventId,
            alert.CameraId,
            alert.ZoneName,
            alert.ViolationType,
            alert.ConfidenceScore,
            alert.SnapshotVideoPath,
            DetectedAt = alert.DetectedAt.ToUniversalTime()
        }, $"Alert {alert.ExternalEventId} logged and notification dispatched.");
    }

    public Task<ServiceResult> ResolveAlertTransactionAsync(
        int alertId, string officerName, string actionTaken, string remarks, bool isFalsePositive = false) =>
        SendActionAsync(HttpMethod.Post, $"alerts/{alertId}/resolve", new
        {
            OfficerName = officerName,
            ActionTaken = actionTaken,
            Remarks = remarks,
            IsFalsePositive = isFalsePositive
        }, "Incident moved to Action History.");

    public Task MarkNotificationReadAsync(int notificationId) =>
        PatchAsync($"notifications/{notificationId}/read");

    public Task MarkAllNotificationsReadAsync() => PatchAsync("notifications/read-all");

    private async Task<List<T>> GetAllPagesAsync<T>(string path)
    {
        var results = new List<T>();
        var pageNumber = 1;
        while (true)
        {
            var page = await GetAsync<ApiPage<T>>($"{path}?page={pageNumber}").ConfigureAwait(false);
            results.AddRange(page.Data);
            if (pageNumber >= page.LastPage)
                return results;

            pageNumber++;
        }
    }

    private async Task<T> GetAsync<T>(string path) where T : class
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, path);
        using var response = await SendAsync(request).ConfigureAwait(false);
        return await response.Content.ReadFromJsonAsync<T>(Json).ConfigureAwait(false)
            ?? throw new HttpRequestException("The SiteGuard API returned an empty response.");
    }

    private async Task PatchAsync(string path)
    {
        using var request = new HttpRequestMessage(HttpMethod.Patch, path);
        using var response = await SendAsync(request).ConfigureAwait(false);
    }

    private async Task<ServiceResult> SendActionAsync(HttpMethod method, string path, object body, string successMessage)
    {
        using var request = new HttpRequestMessage(method, path) { Content = JsonContent.Create(body, options: Json) };
        try
        {
            using var response = await SendAsync(request).ConfigureAwait(false);
            return new ServiceResult(true, successMessage);
        }
        catch (HttpRequestException ex)
        {
            return new ServiceResult(false, ex.Message);
        }
    }

    private async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request)
    {
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

        HttpResponseMessage response;
        try
        {
            response = await client.SendAsync(request).ConfigureAwait(false);
        }
        catch (HttpRequestException ex)
        {
            throw new HttpRequestException($"Could not reach the SiteGuard API at {client.BaseAddress}.", ex);
        }
        catch (OperationCanceledException ex)
        {
            throw new HttpRequestException("The SiteGuard API did not respond in time.", ex);
        }

        if (response.IsSuccessStatusCode)
            return response;

        using (response)
        {
            var message = $"The SiteGuard API returned HTTP {(int)response.StatusCode}.";
            if (response.StatusCode is HttpStatusCode.Conflict or HttpStatusCode.UnprocessableEntity &&
                response.Content.Headers.ContentType?.MediaType == "application/json")
            {
                try
                {
                    var error = await response.Content.ReadFromJsonAsync<ApiError>(Json).ConfigureAwait(false);
                    message = error?.Errors?.Values.SelectMany(errors => errors).FirstOrDefault() ?? error?.Message ?? message;
                }
                catch (JsonException)
                {
                    // Use the HTTP status if the server returns an unreadable error body.
                }
            }

            throw new HttpRequestException(message, statusCode: response.StatusCode, inner: null);
        }
    }

    private static void NormalizeAlert(SafetyAlert alert)
    {
        alert.ZoneName ??= string.Empty;
        alert.DetectedAt = alert.DetectedAt.ToLocalTime();
    }

    private sealed record ApiData<T>(T Data);
    private sealed record ApiPage<T>(List<T> Data, int LastPage);
    private sealed record ApiError(string? Message, Dictionary<string, string[]>? Errors);
}

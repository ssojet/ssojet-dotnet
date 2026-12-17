namespace SSOJet.Management;

/// <summary>Manages webhook endpoints.</summary>
public sealed class WebhooksApi
{
    private readonly ManagementTransport _t;

    internal WebhooksApi(ManagementTransport transport) => _t = transport;

    /// <summary>Returns the environment's webhook endpoints.</summary>
    public async Task<IReadOnlyList<Webhook>> ListAsync(CancellationToken cancellationToken = default)
    {
        var list = await _t.SendAsync(HttpMethod.Get, "/project/webhooks", null, null,
            ManagementJsonContext.Default.WebhookList, cancellationToken).ConfigureAwait(false);
        return list.Webhooks ?? [];
    }

    /// <summary>Adds a webhook endpoint.</summary>
    public Task<Webhook> CreateAsync(CreateWebhookRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentException.ThrowIfNullOrWhiteSpace(request.Url, nameof(request));
        return _t.SendAsync(HttpMethod.Post, "/project/webhooks", null,
            ManagementTransport.Serialize(request with { Events = request.Events ?? [] }, ManagementJsonContext.Default.CreateWebhookRequest),
            ManagementJsonContext.Default.Webhook, cancellationToken);
    }

    /// <summary>Replaces a webhook endpoint's settings.</summary>
    public Task<Webhook> UpdateAsync(string webhookId, UpdateWebhookRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        return _t.SendAsync(HttpMethod.Put, ApiPath.Of("project", "webhooks", ApiPath.Id(webhookId, nameof(webhookId))), null,
            ManagementTransport.Serialize(request with { Events = request.Events ?? [] }, ManagementJsonContext.Default.UpdateWebhookRequest),
            ManagementJsonContext.Default.Webhook, cancellationToken);
    }

    /// <summary>Removes a webhook endpoint.</summary>
    public Task DeleteAsync(string webhookId, CancellationToken cancellationToken = default) =>
        _t.SendAsync(HttpMethod.Delete, ApiPath.Of("project", "webhooks", ApiPath.Id(webhookId, nameof(webhookId))), null, null, cancellationToken);

    /// <summary>
    /// Sends one signed sample event to the endpoint and reports the outcome. <paramref name="eventName"/>,
    /// for example <c>user.created</c>, defaults to the endpoint's first subscribed event.
    /// </summary>
    public Task<WebhookTestResult> TestAsync(string webhookId, string? eventName = null, CancellationToken cancellationToken = default) =>
        _t.SendAsync(HttpMethod.Post, ApiPath.Of("project", "webhooks", ApiPath.Id(webhookId, nameof(webhookId)), "test"), null,
            ManagementTransport.Serialize(new WebhookTestBody(string.IsNullOrEmpty(eventName) ? null : eventName), ManagementJsonContext.Default.WebhookTestBody),
            ManagementJsonContext.Default.WebhookTestResult, cancellationToken);
}

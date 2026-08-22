using System.Net;
using System.Net.Http.Headers;

namespace JibitSharp.Auth;

public sealed class TokenRefreshHandler : DelegatingHandler
{
    private readonly IReadOnlyList<ModuleAuthBinding> _bindings;

    public TokenRefreshHandler(IReadOnlyList<ModuleAuthBinding> bindings)
    {
        _bindings = bindings ?? throw new ArgumentNullException(nameof(bindings));
    }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var failedToken = request.Headers.Authorization?.Parameter;
        var response = await base.SendAsync(request, cancellationToken).ConfigureAwait(false);

        if (response.StatusCode != HttpStatusCode.Unauthorized || failedToken is null || request.RequestUri is null)
        {
            return response;
        }

        var binding = _bindings.FirstOrDefault(b =>
            request.RequestUri.AbsolutePath.Contains(b.PathPrefix, StringComparison.OrdinalIgnoreCase));
        if (binding?.TokenStore is null)
        {
            return response;
        }

        response.Dispose();

        var newToken = await binding.TokenStore.ForceRefreshAsync(failedToken, cancellationToken).ConfigureAwait(false);

        var retryRequest = await CloneAsync(request).ConfigureAwait(false);
        retryRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", newToken);

        return await base.SendAsync(retryRequest, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<HttpRequestMessage> CloneAsync(HttpRequestMessage request)
    {
        var clone = new HttpRequestMessage(request.Method, request.RequestUri);

        if (request.Content is not null)
        {
            var buffer = await request.Content.ReadAsByteArrayAsync().ConfigureAwait(false);
            var content = new ByteArrayContent(buffer);
            foreach (var header in request.Content.Headers)
            {
                content.Headers.TryAddWithoutValidation(header.Key, header.Value);
            }
            clone.Content = content;
        }

        foreach (var header in request.Headers)
        {
            clone.Headers.TryAddWithoutValidation(header.Key, header.Value);
        }

        return clone;
    }
}

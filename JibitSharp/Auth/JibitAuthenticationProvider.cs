using Microsoft.Kiota.Abstractions;
using Microsoft.Kiota.Abstractions.Authentication;

namespace JibitSharp.Auth;

public sealed class JibitAuthenticationProvider : IAuthenticationProvider
{
    private readonly IReadOnlyList<ModuleAuthBinding> _bindings;

    public JibitAuthenticationProvider(IReadOnlyList<ModuleAuthBinding> bindings)
    {
        _bindings = bindings ?? throw new ArgumentNullException(nameof(bindings));
    }

    public async Task AuthenticateRequestAsync(
        RequestInformation request,
        Dictionary<string, object>? additionalAuthenticationContext = null,
        CancellationToken cancellationToken = default)
    {
        var template = request.UrlTemplate ?? string.Empty;
        var binding = _bindings.FirstOrDefault(b => template.Contains(b.PathPrefix, StringComparison.OrdinalIgnoreCase));
        if (binding is null)
        {
            throw new InvalidOperationException($"Request URL template '{template}' does not match any known Jibit module.");
        }

        if (!binding.RequiresCredentials)
        {
            return;
        }

        if (binding.TokenEndpointPathSuffixes.Any(suffix => template.Contains(suffix, StringComparison.OrdinalIgnoreCase)))
        {
            return;
        }

        if (binding.TokenStore is null)
        {
            throw new InvalidOperationException(
                $"No credentials configured for the '{binding.PathPrefix}' module. Set them on JibitClientOptions before calling its endpoints.");
        }

        var token = await binding.TokenStore.GetAccessTokenAsync(cancellationToken).ConfigureAwait(false);
        request.Headers.Add("Authorization", $"Bearer {token}");
    }
}

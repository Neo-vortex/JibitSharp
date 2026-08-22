using JibitSharp.Generated;
using JibitSharp.Generated.Models;

namespace JibitSharp.Auth;

internal static class ModuleAuthBindingFactory
{
    public static IReadOnlyList<ModuleAuthBinding> Create(JibitClientOptions options, Func<JibitApiClient> client)
    {
        return new List<ModuleAuthBinding>
        {
            new("/alpha/", false, null, Array.Empty<string>()),
            CreateCobank(options.Cobank, client),
            CreatePpg(options.Ppg, client),
            CreateIde(options.Ide, client),
            CreateDirectdebit(options.Directdebit, client),
            CreatePulse(options.Pulse, client),
            CreateMzahub(options.Mzahub, client),
        };
    }

    private static ModuleAuthBinding CreateCobank(JibitCredentials? credentials, Func<JibitApiClient> client)
    {
        ITokenStore? store = credentials is null ? null : new TokenStore(
            generate: async ct =>
            {
                var response = await client().Cobank.V1.Tokens.Generate.PostAsync(new TokenRequestDTO
                {
                    ApiKey = credentials.ApiKey,
                    SecretKey = credentials.SecretKey,
                }, cancellationToken: ct).ConfigureAwait(false);
                return new JibitTokenSet(response!.AccessToken!, response.RefreshToken!, null);
            },
            refresh: async (current, ct) =>
            {
                var response = await client().Cobank.V1.Tokens.Refresh.PostAsync(new RefreshTokenRequestDTO
                {
                    AccessToken = current.AccessToken,
                    RefreshToken = current.RefreshToken,
                }, cancellationToken: ct).ConfigureAwait(false);
                return new JibitTokenSet(response!.AccessToken!, response.RefreshToken!, null);
            });

        return new ModuleAuthBinding("/cobank/", true, store,
            new[] { "/cobank/v1/tokens/generate", "/cobank/v1/tokens/refresh" });
    }

    private static ModuleAuthBinding CreatePpg(JibitCredentials? credentials, Func<JibitApiClient> client)
    {
        ITokenStore? store = credentials is null ? null : new TokenStore(
            generate: async ct =>
            {
                var response = await client().Ppg.V3.Tokens.PostAsync(new GenerateTokenRequest
                {
                    ApiKey = credentials.ApiKey,
                    SecretKey = credentials.SecretKey,
                }, cancellationToken: ct).ConfigureAwait(false);
                return new JibitTokenSet(response!.AccessToken!, response.RefreshToken!, null);
            },
            refresh: async (current, ct) =>
            {
                var response = await client().Ppg.V3.Tokens.Refresh.PostAsync(new RefreshTokenRequest
                {
                    RefreshToken = current.RefreshToken,
                }, cancellationToken: ct).ConfigureAwait(false);
                return new JibitTokenSet(response!.AccessToken!, response.RefreshToken!, null);
            });

        return new ModuleAuthBinding("/ppg/", true, store,
            new[] { "/ppg/v3/tokens", "/ppg/v3/tokens/refresh" });
    }

    private static ModuleAuthBinding CreateIde(JibitCredentials? credentials, Func<JibitApiClient> client)
    {
        ITokenStore? store = credentials is null ? null : new TokenStore(
            generate: async ct =>
            {
                var response = await client().Ide.V1.Tokens.Generate.PostAsync(new TokenGenerationRequest
                {
                    ApiKey = credentials.ApiKey,
                    SecretKey = credentials.SecretKey,
                }, cancellationToken: ct).ConfigureAwait(false);
                return new JibitTokenSet(response!.AccessToken!, response.RefreshToken!, null);
            },
            refresh: async (current, ct) =>
            {
                var response = await client().Ide.V1.Tokens.Refresh.PostAsync(new RefreshTokenRequest
                {
                    RefreshToken = current.RefreshToken,
                }, cancellationToken: ct).ConfigureAwait(false);
                return new JibitTokenSet(response!.AccessToken!, response.RefreshToken!, null);
            });

        return new ModuleAuthBinding("/ide/", true, store,
            new[] { "/ide/v1/tokens/generate", "/ide/v1/tokens/refresh" });
    }

    private static ModuleAuthBinding CreateDirectdebit(JibitCredentials? credentials, Func<JibitApiClient> client)
    {
        ITokenStore? store = credentials is null ? null : new TokenStore(
            generate: async ct =>
            {
                var response = await client().Directdebit.Api.V1.Auth.Authenticate.PostAsync(new AuthenticateCommand
                {
                    ApiKey = credentials.ApiKey,
                    SecretKey = credentials.SecretKey,
                }, cancellationToken: ct).ConfigureAwait(false);
                return new JibitTokenSet(response!.AccessToken!, response.RefreshToken!, null);
            },
            refresh: async (current, ct) =>
            {
                var response = await client().Directdebit.Api.V1.Auth.RefreshToken.PostAsync(new RefreshTokenCommand
                {
                    AccessToken = current.AccessToken,
                    RefreshToken = current.RefreshToken,
                }, cancellationToken: ct).ConfigureAwait(false);
                return new JibitTokenSet(response!.AccessToken!, response.RefreshToken!, null);
            });

        return new ModuleAuthBinding("/directdebit/", true, store,
            new[] { "/directdebit/api/v1/auth/authenticate", "/directdebit/api/v1/auth/refresh-token" });
    }

    private static ModuleAuthBinding CreatePulse(JibitCredentials? credentials, Func<JibitApiClient> client)
    {
        ITokenStore? store = credentials is null ? null : new TokenStore(
            generate: async ct =>
            {
                var response = await client().Pulse.Api.V1.Auth.Authenticate.PostAsync(new AuthenticateCommand
                {
                    ApiKey = credentials.ApiKey,
                    SecretKey = credentials.SecretKey,
                }, cancellationToken: ct).ConfigureAwait(false);
                return new JibitTokenSet(response!.AccessToken!, response.RefreshToken!, null);
            },
            refresh: async (current, ct) =>
            {
                var response = await client().Pulse.Api.V1.Auth.RefreshToken.PostAsync(new RefreshTokenCommand
                {
                    AccessToken = current.AccessToken,
                    RefreshToken = current.RefreshToken,
                }, cancellationToken: ct).ConfigureAwait(false);
                return new JibitTokenSet(response!.AccessToken!, response.RefreshToken!, null);
            });

        return new ModuleAuthBinding("/pulse/", true, store,
            new[] { "/pulse/api/v1/auth/authenticate", "/pulse/api/v1/auth/refresh-token" });
    }

    private static ModuleAuthBinding CreateMzahub(JibitCredentials? credentials, Func<JibitApiClient> client)
    {
        ITokenStore? store = credentials is null ? null : new TokenStore(
            generate: async ct =>
            {
                var response = await client().Mzahub.V1.Auth.Login.PostAsync(new LoginRequestDTO
                {
                    ApiKey = credentials.ApiKey,
                    SecretKey = credentials.SecretKey,
                }, cancellationToken: ct).ConfigureAwait(false);
                return ToTokenSet(response!);
            },
            refresh: async (current, ct) =>
            {
                var response = await client().Mzahub.V1.Auth.Refresh.PostAsync(new RefreshLoginRequestDTO
                {
                    RefreshToken = current.RefreshToken,
                }, cancellationToken: ct).ConfigureAwait(false);
                return ToTokenSet(response!);
            });

        return new ModuleAuthBinding("/mzahub/", true, store,
            new[] { "/mzahub/v1/auth/login", "/mzahub/v1/auth/refresh" });
    }

    private static JibitTokenSet ToTokenSet(LoginResponseDTO response)
    {
        var expiresAt = response.ExpiresIn is { } seconds
            ? DateTimeOffset.UtcNow.AddSeconds(seconds)
            : (DateTimeOffset?)null;
        return new JibitTokenSet(response.AccessToken!, response.RefreshToken!, expiresAt);
    }
}

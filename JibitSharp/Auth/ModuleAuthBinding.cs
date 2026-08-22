namespace JibitSharp.Auth;

public sealed record ModuleAuthBinding(
    string PathPrefix,
    bool RequiresCredentials,
    ITokenStore? TokenStore,
    IReadOnlyList<string> TokenEndpointPathSuffixes);

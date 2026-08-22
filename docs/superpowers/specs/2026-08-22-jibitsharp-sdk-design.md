# JibitSharp SDK — Design

## Purpose

Build a full, idiomatic, high-performance C# SDK for Jibit's API surface,
described by `openapi/document.json` (OpenAPI 3.1, vendored from
`/home/neo/Desktop/document.json`). The spec covers 8 independent Jibit
products under one base URL (`https://napi.jibit.ir`):

| Tag (fa)              | `fileName` | Description                          |
|------------------------|------------|---------------------------------------|
| کوبانک (حساب‌ها)        | cobank     | Cobank / accounts                     |
| درگاه پرداخت           | ppg        | Payment gateway                       |
| احراز هویت بایومتریک   | alpha      | Biometric authentication              |
| پیامک                  | pulse      | SMS                                    |
| استعلامی               | ide        | Inquiry/verification services         |
| قرارداد دیجیتال        | mzahub-core| Digital contract (merchant/core)      |
| امضا دیجیتال           | mzahub-client | Digital signature (embedded-sign) |
| دایرکت دبیت            | directdebit| Direct debit                          |

Scale: 143 paths, 147 operations, 189 component schemas.

## Key facts discovered during spike

- Each of the 8 products has its own independent credential flow:
  apiKey/secretKey → `{accessToken, refreshToken}` via a per-module
  `.../tokens/generate` and `.../tokens/refresh` (or `/auth/authenticate`
  and `/auth/refresh-token`) pair. There is no single unified login.
- Most protected operations declare `Authorization` as an explicit
  **header parameter** in the OpenAPI doc rather than wiring the
  `bearerAuth` security scheme. Despite that, when generated with Kiota,
  `Authorization` does **not** appear as a method parameter — Kiota
  expects it injected by the HTTP pipeline (`IAuthenticationProvider`),
  which is exactly the shape we want for centralized, automatic token
  management.
- `Microsoft.OpenApi.Kiota` (installed as a global dotnet tool,
  `Microsoft.OpenApi.Kiota` v1.34.1) parses and generates from this
  document successfully. A full C# generation run against the real spec
  produced ~370 files / ~31k lines under a `JibitApiClient` root client
  with one navigation property per product tag (`Alpha`, `Cobank`,
  `Directdebit`, `Ide`, `Mzahub`, `Ppg`, `Pulse`), matching the tag
  structure 1:1.
- That generated output **builds cleanly** (0 errors/warnings) against
  `net10.0` with only `Microsoft.Kiota.Bundle` (v2.0.0) as a dependency.
  `Microsoft.Kiota.Bundle`/`Microsoft.Kiota.Abstractions` v2.0.0 ship
  `net8.0` and `net10.0` lib assets (plus `netstandard2.x`), so
  multi-targeting `net8.0;net9.0;net10.0` is viable (`net9.0` consumers
  resolve the `net8.0` assets, which is standard and fine).
- The spec has 3 known defects that affect generation quality:
  1. 5 operations reference `$ref: '#/components/responses/ValidationException'`,
     which does not exist (`components.responses` only defines
     `ErrorResponse`). Kiota silently skips generating typed error
     handling for these operations, leaving them without an error
     model mapping.
  2. `POST /ide/v1/services/ocr/national-card`'s 200 response
     `$ref`s `#/components/schemas/OcrNationalCardResponse`, which is not
     defined anywhere in `components.schemas`. Kiota falls back to an
     untyped response (`UntypedNode`) for this one operation. **Resolved
     for now:** define `OcrNationalCardResponse` in the normalized spec
     by pattern-matching its closest sibling, `ideOcrCheque`
     (`POST /ide/v1/services/ocr/cheque`), which returns an inline
     `{ chequeNumber: string, confidence: number }`. The national-card
     request accepts a `requiredFields` form field whose example value
     (`"firstName,lastName,nationalCode"`) is the only hint at real
     field names, so `OcrNationalCardResponse` is modeled as
     `firstName`, `lastName`, `nationalCode` (all nullable strings) plus
     `confidence` (nullable number, matching the cheque sibling), **with
     `additionalProperties: true`** so any other field Jibit actually
     returns still deserializes instead of being dropped. This is a
     provisional best-guess, not a confirmed contract — the user will
     supply the real response shape later if it turns out to differ, at
     which point `additionalProperties` narrows to the confirmed fields.
  3. `GET /ide/v1/services/social/credit/inquiry`'s 200 response is a
     `oneOf` of `CreditScoreInquiryResponse` / `CreditScoringInquiryResponse`
     with no `discriminator`, which Kiota warns will cause serialization
     ambiguity.
- ~31 of the generated request-builder files already have proper
  Kiota error-mapping (via correctly-`$ref`'d responses), confirming the
  error model works end-to-end once the 3 defects above are patched.

## Non-goals

- Not fixing or reverse-engineering the *server side* (Jibit's API) —
  only working around known spec defects in the client we generate.
- Not implementing inbound webhook/callback signature verification for
  `basicAuth` provider callbacks — those secure requests *arriving at*
  the merchant's server, not requests this SDK sends. Out of scope
  unless requested later.
- Not chasing 100% hand-crafted "resource verb" method names (e.g. a
  bespoke `CreateSettlementAsync`) on top of every one of the 147
  generated operations. The generated navigation-tree calls
  (`client.Cobank.V1.Orders.Settlement.PostAsync(...)`) are the public
  API for individual operations; hand-written code is reserved for
  cross-cutting concerns (auth, resilience, DI, exceptions), not
  per-operation wrapping. This avoids an entire second surface that
  would silently drift out of sync on spec updates.
- Not supporting .NET Framework / netstandard2.0 consumers (multi-target
  is net8.0/net9.0/net10.0 only, per user decision).

## Architecture

### Repo layout

```
JibitSharp.slnx
openapi/
  document.json                    # vendored spec, source of truth (byte-identical to input)
  document.normalized.json         # generated: defect-patched copy fed to Kiota (gitignored)
src/
  JibitSharp/
    JibitSharp.csproj              # multi-target net8.0;net9.0;net10.0
    Generated/                     # Kiota output, committed to git, regenerated via script
    Auth/
      JibitCredentials.cs          # per-module apiKey/secretKey record
      ITokenStore.cs
      TokenStore.cs                # thread-safe cache + refresh-ahead-of-expiry per module
      JibitAuthenticationProvider.cs  # IAuthenticationProvider: URL->module->token->header
      TokenRefreshHandler.cs       # DelegatingHandler: catch 401, refresh once, retry once
    JibitClient.cs                 # thin wrapper: owns RequestAdapter, exposes generated root client's module properties
    JibitClientOptions.cs          # base URL override, per-module credentials, timeouts
    DependencyInjection/
      ServiceCollectionExtensions.cs  # AddJibitSharp(...)
    Exceptions/
      JibitApiException.cs         # wraps generated Error{code,message} + HTTP status + module
tools/
  JibitSharp.SpecNormalizer/       # small console tool implementing the 3 documented patches
scripts/
  generate.sh                      # runs SpecNormalizer, then pinned `kiota generate`
tests/
  JibitSharp.Tests/                # xunit; fakes HttpClient's handler; no live network calls
```

### Codegen pipeline

`scripts/generate.sh`:
1. Runs `tools/JibitSharp.SpecNormalizer` against `openapi/document.json`,
   applying exactly the 3 documented patches (repoint the 5 broken
   `$ref`s to `ErrorResponse`; define `OcrNationalCardResponse` per the
   provisional shape described above under "Key facts discovered during
   spike", defect #2; add a `discriminator` — or if the two credit-score
   schemas are structurally incompatible for discrimination, split the
   `oneOf` into a single merged schema — whichever the two response
   schemas' actual shapes support). Output: `openapi/document.normalized.json`.
2. Invokes `kiota generate --openapi openapi/document.normalized.json
   --language csharp --class-name JibitApiClient --namespace-name
   JibitSharp.Generated --output src/JibitSharp/Generated
   --exclude-backward-compatible`, with the Kiota version pinned
   (`Microsoft.OpenApi.Kiota` version recorded in the script).

Generated code is committed like any other source. Consumers of the
published NuGet package never need Kiota installed; only SDK
maintainers re-run `scripts/generate.sh` when `openapi/document.json`
changes.

### Public API shape

`JibitClient` is a thin, hand-written wrapper around one generated
`JibitApiClient` root (one shared `HttpClient` / `IRequestAdapter`):

```csharp
var client = new JibitClient(new JibitClientOptions
{
    Cobank = new JibitCredentials(apiKey, secretKey),
    Ppg    = new JibitCredentials(apiKey2, secretKey2),
    // only configure the modules you actually use
});

var order = await client.Ppg.V3.Orders.PostAsync(new CreateOrderRequestDTO { ... });
var settlementReceipt = await client.Cobank.V1.Orders.Settlement.PostAsync(new SettlementRequestDTO { ... });
```

`client.Alpha`, `client.Cobank`, `client.Directdebit`, `client.Ide`,
`client.Mzahub`, `client.Ppg`, `client.Pulse` are the generated
navigation trees, exposed directly — no re-wrapping of the 147
individual operations. Models (189 schemas) are the Kiota-generated
records/classes, used as-is as the SDK's public model types.

A DI-friendly entry point is also provided:

```csharp
services.AddJibitSharp(options => {
    options.Cobank = new JibitCredentials(apiKey, secretKey);
});
// then inject JibitClient via constructor
```

### Auth design

- `JibitCredentials(string ApiKey, string SecretKey)` per module the
  caller configures.
- `ITokenStore` / `TokenStore`: one instance per configured module.
  Holds current `{accessToken, refreshToken, expiresAt}`; a
  `SemaphoreSlim`-guarded `GetValidTokenAsync()` returns the cached
  token if still valid (with a small refresh-ahead margin), otherwise
  calls that module's `.../tokens/refresh` (or generates fresh via
  `.../tokens/generate` if there's no refresh token yet), all
  single-flighted so concurrent callers don't stampede the token
  endpoint.
- `JibitAuthenticationProvider : IAuthenticationProvider`: on
  `AuthenticateRequestAsync`, reads `request.UrlTemplate` (a string
  already available on `RequestInformation`, no URI parsing needed),
  matches it against the 8 known module path prefixes
  (`/alpha/`, `/cobank/`, `/directdebit/`, `/ide/`, `/mzahub/`, `/ppg/`,
  `/pulse/`), skips injection for that module's own token
  generate/refresh endpoints (and any explicitly `security: []`
  operations), otherwise calls that module's `TokenStore` and sets
  `Authorization: Bearer <token>`.
- `TokenRefreshHandler : DelegatingHandler`: wraps the send call; on a
  401 response, force-refreshes the relevant module's token once and
  retries the request once. Prevents infinite retry loops (max 1 retry
  per logical request).
- If a caller invokes an operation under a module they never configured
  credentials for, `JibitAuthenticationProvider` throws a clear
  `InvalidOperationException` at request time rather than silently
  sending an unauthenticated request.

### HTTP pipeline / performance

- `HttpClient` obtained via `IHttpClientFactory` (registered by
  `AddJibitSharp`), so socket/connection pooling is managed correctly
  (`SocketsHttpHandler` under the hood, no socket exhaustion).
- `Microsoft.Extensions.Http.Resilience` (Polly v8) standard resilience
  handler for transient-fault retry, timeout, and circuit-breaking,
  configurable via `JibitClientOptions`.
- `System.Text.Json` source-generated `JsonSerializerContext` for all
  generated models (reflection-free (de)serialization, AOT/trimming
  friendly) — Kiota's C# generator supports this via its System.Text.Json
  serialization backend; confirmed as part of the default
  `Microsoft.Kiota.Serialization.Json` package used by `Bundle`.
- `ValueTask`/`CancellationToken` used throughout where Kiota already
  generates them; no sync-over-async anywhere in hand-written code.
- `Nullable` reference types enabled solution-wide (already set in the
  scaffolded `.csproj`).

### Error handling

- For the ~142 operations with correctly-resolvable error responses,
  Kiota's generated error mapping already throws a typed exception
  carrying the `Error { code, message }` model on non-2xx responses.
- `JibitApiException` (hand-written, thin): wraps the underlying
  generated exception's `Error` payload plus `HttpStatusCode` and the
  originating module name, giving callers one consistent exception type
  to catch (`catch (JibitApiException ex) { ex.Code; ex.Message; ex.Module; }`)
  regardless of which of the 8 products raised it. Implemented via
  Kiota's per-operation `errorMapping` hook (a small shared helper
  invoked from generated call sites is not necessary — Kiota's
  generated exception types can be caught and rethrown/wrapped once at
  the `TokenRefreshHandler`/pipeline level, or documented as-is;
  finalize exact mechanism during implementation).
- The `POST /ide/v1/services/ocr/national-card` endpoint (spec defect
  #2) is documented as returning an untyped node; callers needing
  structure must parse it manually until Jibit fixes the spec.

### Testing strategy

- `xunit` + a fake `HttpMessageHandler` (no live network calls, no
  sandbox credentials required) to verify:
  - Correct URL/method/body shaping for a representative sample of
    operations across all 8 modules.
  - `JibitAuthenticationProvider` picks the right module's token and
    skips injection for token endpoints.
  - `TokenStore` single-flights concurrent refreshes and respects
    expiry.
  - `TokenRefreshHandler` retries exactly once on 401 and surfaces the
    error otherwise.
  - Model (de)serialization round-trips using response examples drawn
    from `document.json` where present.
- No integration/live-API test suite in this phase (no sandbox
  credentials available); structured so one can be added later behind
  an opt-in trait/category.

### Packaging

- Single NuGet package `JibitSharp` targeting `net8.0;net9.0;net10.0`.
- Version starts at `0.1.0` (pre-1.0, surface not yet exercised against
  a real Jibit sandbox).
- `README.md` documents: install, per-module credential setup, the 3
  known spec defects and their workarounds, and the regeneration
  workflow for maintainers.

## Open questions to resolve during implementation

- Exact mechanism for unifying Kiota's per-operation generated exception
  types into the single `JibitApiException` (candidates: wrap at the
  `IRequestAdapter`/handler level by catching `ApiException`-derived
  types and rethrowing, vs. a documented "generated exceptions already
  expose `.Error`, `JibitApiException` is just a marker/alias" — pick
  whichever is cleaner once the generated exception base type is
  inspected directly).

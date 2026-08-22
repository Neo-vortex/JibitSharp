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
- The spec has 5 known defects that affect generation quality:
  1. **(Most impactful)** 130 of 169 response definitions (77%) across
     the whole document use a `*/*` content-type key instead of
     `application/json`, even though 121 of those `$ref` a normal named
     object schema and the other 9 are bare arrays — none are actually
     binary. Kiota does not recognize `*/*` as JSON and silently
     degrades every one of these to a raw `Task<Stream?>` return instead
     of a typed model — this hits the vast majority of operations,
     including every one of the 6 modules' token generate/refresh
     endpoints. Verified fix: rewrite every response `content["*/*"]`
     key to `content["application/json"]` wherever `application/json`
     isn't already present. Confirmed via a real generation run that
     this alone turns e.g. `cobankGenerateToken`'s `Task<Stream?>` into
     `Task<TokenResponseDTO?>` and `cobankCreateSettlement`'s into
     `Task<ApiAugmentedTransferResponseDTO?>`, with only 9 responses
     legitimately remaining untyped afterward (genuinely-contentless
     `200`s with no `content` block at all, e.g.
     `PUT /directdebit/api/v1/mandate/revoke`, and one genuine
     `text/markdown` response) — i.e. the patch is precise and doesn't
     touch anything that wasn't actually meant to be JSON.
  2. 5 operations reference `$ref: '#/components/responses/ValidationException'`,
     which does not exist (`components.responses` only defines
     `ErrorResponse`). Kiota silently skips generating typed error
     handling for these operations, leaving them without an error
     model mapping.
  3. `POST /ide/v1/services/ocr/national-card`'s 200 response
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
  4. `GET /ide/v1/services/social/credit/inquiry`'s 200 response is a
     `oneOf` of `CreditScoreInquiryResponse` (`{ state: string }`) and
     `CreditScoringInquiryResponse` (`{ nationalCode: string, data:
     CreditScoringData }`) with no `discriminator`, which Kiota warns
     will cause serialization ambiguity. The two schemas share no common
     field to discriminate on. **Resolved:** merge them into one new
     schema, `CreditInquiryResponse`, with all three fields (`state`,
     `nationalCode`, `data`) optional, and point the response's schema
     at it directly instead of the `oneOf`.
  5. **Found during Task 10's implementation (subagent-driven build), not
     during original design:** 95 of the 147 operations declare **no**
     non-2xx response of any kind — not a broken `$ref` like defect #2,
     just nothing. Defects #1/#2 only repair operations that *already
     declare* an error response; they do nothing for these 95, so Kiota
     generates no `errorMapping` for them and a non-2xx call throws the
     generic `Microsoft.Kiota.Abstractions.ApiException` instead of the
     aliased `JibitApiException`, breaking the "one exception type"
     guarantee below for roughly two-thirds of the API surface. This
     directly contradicts an earlier draft of this section's claim that
     patching defects #1/#2 covers "all 147" operations — that premise
     was never independently checked against how many operations declare
     zero error responses to begin with, and it was wrong. **Resolved:**
     add a `default: { $ref: '#/components/responses/ErrorResponse' }`
     response to every operation that has none, the same target schema
     defect #2 already repoints broken refs to — this isn't fabricating
     a new server-side contract, it's extending the one the other 52
     operations already establish to the ones whose documentation is
     merely incomplete, consistent with every other defect found in this
     document so far (all incompleteness, never genuine behavioral
     inconsistency).
- ~31 of the generated request-builder files already have proper Kiota
  error-mapping (via correctly-`$ref`'d responses) even before any
  patching, confirming the error model works end-to-end once defects
  #1 and #2 above are patched (which bring the rest of the operations
  up to the same standard).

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
JibitSharp/
  JibitSharp.csproj                # multi-target net8.0;net9.0;net10.0
  GlobalUsings.cs                  # global using alias: JibitApiException = Generated.Models.Error
  Generated/                       # Kiota output, committed to git, regenerated via script
  Auth/
    JibitCredentials.cs            # per-module apiKey/secretKey record
    JibitTokenSet.cs               # {AccessToken, RefreshToken, ExpiresAt?}
    ITokenStore.cs
    TokenStore.cs                  # thread-safe cache + single-flight refresh, generic over generate/refresh delegates
    ModuleAuthBinding.cs           # {PathPrefix, RequiresCredentials, TokenStore?, TokenEndpointSuffixes}
    ModuleAuthBindingFactory.cs    # builds the 7 module bindings from JibitClientOptions
    JibitAuthenticationProvider.cs # IAuthenticationProvider: URL prefix -> module -> token -> header
    TokenRefreshHandler.cs         # DelegatingHandler: catch 401, force-refresh once, retry once
  JibitClient.cs                   # composition root: owns HttpClientRequestAdapter, exposes generated root client's module properties
  JibitClientOptions.cs            # base URL override, per-module credentials
  DependencyInjection/
    ServiceCollectionExtensions.cs # AddJibitSharp(...)
JibitSharp.SpecNormalizer/
  Program.cs                       # CLI: normalize <input> <output>
  SpecPatcher.cs                   # pure JsonNode -> JsonNode transform (the 4 patches)
scripts/
  generate.sh                      # runs SpecNormalizer, then pinned `kiota generate`
JibitSharp.Tests/                  # xunit; fakes HttpClient's handler; no live network calls
```

### Codegen pipeline

`scripts/generate.sh`:
1. Runs `JibitSharp.SpecNormalizer` against `openapi/document.json`,
   applying exactly the 5 documented patches, in order:
   1. Rewrite every response `content["*/*"]` key to
      `content["application/json"]` wherever `application/json` isn't
      already present (defect #1 — the high-impact one).
   2. Repoint the 5 broken `$ref: '#/components/responses/ValidationException'`
      responses to `#/components/responses/ErrorResponse` (defect #2).
   3. Add the `OcrNationalCardResponse` schema per the provisional shape
      described above under "Key facts discovered during spike", defect
      #3.
   4. Replace the credit-inquiry `oneOf` with a `$ref` to a new merged
      `CreditInquiryResponse` schema (defect #4).
   5. Add a `default: { $ref: '#/components/responses/ErrorResponse' }`
      response to every operation that declares no non-2xx response at
      all (defect #5 — found only once real generated output was
      exercised end-to-end in Task 10 of the implementation plan, not
      during original design).

   Output: `openapi/document.normalized.json`.
2. Invokes `kiota generate --openapi openapi/document.normalized.json
   --language csharp --class-name JibitApiClient --namespace-name
   JibitSharp.Generated --output JibitSharp/Generated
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

Of the 8 doc *tags*, `mzahub-core` and `mzahub-client` both live under the
same `/mzahub` URL prefix and (confirmed: `/mzahub/v1/merchant/contract-sign/*`
operations require `Authorization` but have no auth endpoints of their
own) share the one `/mzahub/v1/auth/login` credential — so there are 7
URL-prefix-level auth domains, not 8: `alpha`, `cobank`, `directdebit`,
`ide`, `mzahub`, `ppg`, `pulse`. `alpha` has no token endpoint and none
of its 5 operations declare any auth requirement at all (confirmed: no
`security`, no `Authorization` header param) — it is permanently
exempt from the auth pipeline, not "a module the caller can configure".

- `JibitCredentials(string ApiKey, string SecretKey)`: per-module
  credentials the caller sets on `JibitClientOptions` for the 6
  credentialed modules (all but `alpha`).
- `ITokenStore` / `TokenStore`: **one reusable class**, not one per
  module — it's generic over two injected delegates,
  `Func<CancellationToken, Task<JibitTokenSet>> generate` and
  `Func<JibitTokenSet, CancellationToken, Task<JibitTokenSet>> refresh`,
  so the token-caching/refresh/single-flight logic is written and
  tested once. `ModuleAuthBindingFactory` instantiates it 6 times (one
  per credentialed module), each time closing over that module's
  specific generated token generate/refresh calls and DTO field names.
  `JibitTokenSet` is `{ AccessToken, RefreshToken, ExpiresAt? }` —
  `ExpiresAt` is nullable because only `mzahub`'s `LoginResponseDTO`
  returns an `expiresIn`; the other 5 modules' token responses
  (`TokenResponseDTO`, `TokenResponse`, `TokenDto`,
  `AuthenticationResponse` ×2) carry no expiry at all. `GetAccessTokenAsync`
  (`SemaphoreSlim`-guarded, single-flighted) returns the cached token
  unless `ExpiresAt` is set and within a refresh margin of now (proactive
  refresh — only `mzahub` benefits from this); for the other 5 modules
  it trusts the cached token until something actually rejects it, at
  which point `TokenRefreshHandler` below drives a reactive refresh.
  `ForceRefreshAsync(string failedAccessToken, ...)` takes the token
  that just got a 401 and only performs a network refresh if the cache
  still holds that same (now-known-bad) token — if another concurrent
  caller already refreshed past it, it returns the newer cached token
  instead of refreshing twice.
- `JibitAuthenticationProvider : IAuthenticationProvider`: on
  `AuthenticateRequestAsync`, reads `request.UrlTemplate` (a string
  already available on `RequestInformation`, no URI parsing needed) and
  matches it against the 7 module path prefixes. For `alpha`, returns
  immediately (no header). For the other 6, skips injection when the
  template matches that module's own token generate/refresh path,
  otherwise awaits that module's `TokenStore.GetAccessTokenAsync` and
  sets `Authorization: Bearer <token>`. If a caller invokes an operation
  under one of the 6 credentialed modules without having configured
  credentials for it, it throws `InvalidOperationException` at request
  time rather than silently sending an unauthenticated request.
- `TokenRefreshHandler : DelegatingHandler`: wraps the send call; on a
  401 response with a `Bearer` auth header present, calls that module's
  `TokenStore.ForceRefreshAsync` with the token that failed, clones the
  original request with the refreshed token, and retries exactly once
  (never recurses — a second 401 is returned to the caller as-is).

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

Confirmed directly from generated output: Kiota's C# generator makes the
shared `Error` schema (`{ code, message }`) itself extend
`Microsoft.Kiota.Abstractions.ApiException` (`public partial class Error
: ApiException, IAdditionalDataHolder, IParsable`), which in turn extends
`System.Exception` and adds `ResponseStatusCode` (`int`) and
`ResponseHeaders`. Every operation with an error response declared in the
normalized spec shares this exact same generated `Error` type in its
`errorMapping` — which, once defect #5 is patched, is all 147 operations
(defect #5 is precisely what makes this "all 147" rather than the 52 that
originally declared one), so there is exactly **one** exception type
thrown across the entire SDK — no hand-written wrapper class is needed.
`JibitSharp/GlobalUsings.cs` adds
`global using JibitApiException = JibitSharp.Generated.Models.Error;` so
callers write `catch (JibitApiException ex) { ex.Code; ex.Message;
ex.ResponseStatusCode; }` — a zero-cost alias, not a wrapper.
- The `POST /ide/v1/services/ocr/national-card` endpoint (spec defect
  #3) is documented as returning the provisional `OcrNationalCardResponse`
  shape (not untyped, since defect #1's fix also makes this operation's
  response resolve as JSON); callers needing fields beyond the
  provisional guess use its `AdditionalData` until Jibit confirms the
  real shape.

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
- `README.md` documents: install, per-module credential setup, the 4
  known spec defects and their workarounds, and the regeneration
  workflow for maintainers.

## Open questions to resolve during implementation

None — the codegen approach, auth wiring, and error-handling mechanism
were all validated directly against real generation output during
design, so implementation can proceed without deferred decisions.

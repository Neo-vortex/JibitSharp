# JibitSharp

Unofficial C# SDK for [Jibit](https://jibit.ir)'s APIs: Cobank (accounts),
payment gateway (PPG), biometric authentication (Alpha), SMS (Pulse),
inquiry services (IDE), digital contract/signature (MzaHub), and direct
debit.

## Install

```
dotnet add package JibitSharp
```

## Usage

```csharp
var client = new JibitClient(new JibitClientOptions
{
    Cobank = new JibitCredentials(apiKey, secretKey),
    // only configure the modules you actually use — Alpha needs none
});

var result = await client.Cobank.V1.Orders.Settlement.PostAsync(new SettlementRequestDTO
{
    // ...
});
```

Credentials are per module (`Cobank`, `Ppg`, `Ide`, `Directdebit`, `Pulse`,
`Mzahub`) — each is an independent apiKey/secretKey pair with its own
token lifecycle, which `JibitClient` manages automatically (generation,
caching, and refresh on expiry or a `401`). `Alpha` has no token flow and
needs no credentials.

Every one of the 147 generated operations is reachable through
`client.{Alpha,Cobank,Directdebit,Ide,Mzahub,Ppg,Pulse}` following the
same URL-shaped navigation Kiota generates, e.g.
`client.Ppg.V3.Purchases.PostAsync(...)`.

### Dependency injection

```csharp
services.AddJibitSharp(options =>
{
    options.Cobank = new JibitCredentials(apiKey, secretKey);
});
```

Registers a singleton `JibitClient` backed by a pooled, resilient
`HttpClient` (`Microsoft.Extensions.Http.Resilience`'s standard handler:
retry, timeout, circuit breaker).

### Errors

Every operation throws `JibitApiException` (an alias for the generated
`Error` model) on a non-2xx response, exposing `Code`, `Message`, and
`ResponseStatusCode` — one exception type regardless of which product
raised it.

## Known spec limitations

The vendored OpenAPI document (`openapi/document.json`) has a few
confirmed defects, worked around by `JibitSharp.SpecNormalizer` at build
time (see `docs/superpowers/specs/2026-08-22-jibitsharp-sdk-design.md`
for the full detail):

- `POST /ide/v1/services/ocr/national-card`'s response
  (`OcrNationalCardResponse`) is a provisional best-guess shape
  (`firstName`, `lastName`, `nationalCode`, `confidence`, plus
  `AdditionalData` for anything else Jibit actually returns) since the
  real schema is missing from the spec.
- `/mzahub/v1/merchant/contract-sign/*` operations require an
  `X-REAL-IP` header per the spec. Kiota does not generate a typed
  convenience parameter for it, but you can set it via the generic
  `requestConfiguration.Headers` mechanism:

  ```csharp
  await client.Mzahub.V1.Merchant.ContractSign.VoiceCaptcha.PostAsync(
      body,
      rc => rc.Headers.Add("X-REAL-IP", ip));
  ```

  Custom headers are automatically preserved across token-refresh retries.

## Regenerating the client

After `openapi/document.json` changes:

```
./scripts/generate.sh
```

Requires the `Microsoft.OpenApi.Kiota` global tool (installed
automatically by the script if missing, pinned to `1.34.1`).

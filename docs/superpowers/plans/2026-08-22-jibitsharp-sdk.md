# JibitSharp SDK Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Build a full, idiomatic, high-performance C# SDK for Jibit's 8-product API surface (147 operations, 189 schemas) described by `openapi/document.json`.

**Architecture:** A Kiota-generated client (`JibitSharp/Generated/`) provides all 147 operations and 189 models directly, fed by a normalized copy of the spec that fixes 4 confirmed spec defects. A thin hand-written layer (`JibitClient`, `JibitAuthenticationProvider`, `TokenRefreshHandler`, `TokenStore`) adds automatic per-module credential/token management on top, without wrapping any of the 147 generated operations individually.

**Tech Stack:** .NET (`net8.0;net9.0;net10.0`), Microsoft.OpenApi.Kiota (codegen, dev-time only), Microsoft.Kiota.Bundle 2.0.0, Microsoft.Extensions.Http.Resilience 10.9.0, System.Text.Json (via Kiota), xunit 2.9.3.

**Spec:** `docs/superpowers/specs/2026-08-22-jibitsharp-sdk-design.md`

## Global Constraints

- `JibitSharp/JibitSharp.csproj` targets `net8.0;net9.0;net10.0`. `JibitSharp.Tests` and `JibitSharp.SpecNormalizer` target `net10.0` only (dev-time/test-only projects, no need to multi-target).
- `<ImplicitUsings>enable</ImplicitUsings>` and `<Nullable>enable</Nullable>` on every project.
- Kiota global tool pinned to version `1.34.1` (`Microsoft.OpenApi.Kiota`).
- `Microsoft.Kiota.Bundle` version `2.0.0` in `JibitSharp.csproj`.
- `Microsoft.Extensions.Http.Resilience` version `10.9.0` and `Microsoft.Extensions.DependencyInjection.Abstractions` version `10.0.11` in `JibitSharp.csproj`.
- Test packages: `Microsoft.NET.Test.Sdk` `18.9.0`, `xunit` `2.9.3`, `xunit.runner.visualstudio` `3.1.4`, `Microsoft.Extensions.DependencyInjection` (concrete) `10.0.11` — all in `JibitSharp.Tests.csproj` only.
- Default base URL: `https://napi.jibit.ir`.
- Never hand-wrap any of the 147 generated operations with bespoke method names — `JibitClient.{Alpha,Cobank,Directdebit,Ide,Mzahub,Ppg,Pulse}` expose the generated navigation trees directly.
- `JibitApiException` is a `global using` alias for `JibitSharp.Generated.Models.Error` (confirmed to already extend `Microsoft.Kiota.Abstractions.ApiException`) — never a hand-written wrapper class.
- 7 module URL-prefix auth domains: `alpha` (no auth, ever — no credentials concept), `cobank`, `directdebit`, `ide`, `mzahub`, `ppg`, `pulse` (each configurable via `JibitCredentials` on `JibitClientOptions`).
- No live network calls in any test — every test uses a fake `HttpMessageHandler`.
- Every C# file uses file-scoped namespaces (`namespace X;`) unless the file is a top-level-statements `Program.cs`.

---

### Task 1: Solution scaffold — multi-target SDK project and test project

**Files:**
- Modify: `JibitSharp/JibitSharp.csproj`
- Delete: `JibitSharp/Class1.cs`
- Create: `JibitSharp.Tests/JibitSharp.Tests.csproj`
- Create: `JibitSharp.Tests/ScaffoldTests.cs`
- Modify: `JibitSharp.slnx`

**Interfaces:**
- Produces: an empty, buildable `JibitSharp` class library (multi-target) and a working `JibitSharp.Tests` xunit project referencing it, wired into the solution. All later tasks add files under these two projects.

- [ ] **Step 1: Replace `JibitSharp/JibitSharp.csproj` and delete the scaffold class**

Delete `JibitSharp/Class1.cs`.

Replace `JibitSharp/JibitSharp.csproj` with:

```xml
<Project Sdk="Microsoft.NET.Sdk">

    <PropertyGroup>
        <TargetFrameworks>net8.0;net9.0;net10.0</TargetFrameworks>
        <ImplicitUsings>enable</ImplicitUsings>
        <Nullable>enable</Nullable>
        <RootNamespace>JibitSharp</RootNamespace>
    </PropertyGroup>

</Project>
```

- [ ] **Step 2: Verify the (now-empty) library builds**

Run: `dotnet build JibitSharp/JibitSharp.csproj`
Expected: `Build succeeded.` with 0 errors (0 source files is a valid empty library).

- [ ] **Step 3: Create the test project**

Create `JibitSharp.Tests/JibitSharp.Tests.csproj`:

```xml
<Project Sdk="Microsoft.NET.Sdk">

    <PropertyGroup>
        <TargetFramework>net10.0</TargetFramework>
        <ImplicitUsings>enable</ImplicitUsings>
        <Nullable>enable</Nullable>
        <IsPackable>false</IsPackable>
        <RootNamespace>JibitSharp.Tests</RootNamespace>
    </PropertyGroup>

    <ItemGroup>
        <PackageReference Include="Microsoft.NET.Test.Sdk" Version="18.9.0" />
        <PackageReference Include="xunit" Version="2.9.3" />
        <PackageReference Include="xunit.runner.visualstudio" Version="3.1.4" />
    </ItemGroup>

    <ItemGroup>
        <ProjectReference Include="..\JibitSharp\JibitSharp.csproj" />
    </ItemGroup>

    <ItemGroup>
        <Using Include="Xunit" />
    </ItemGroup>

</Project>
```

- [ ] **Step 4: Write a scaffold sanity test**

Create `JibitSharp.Tests/ScaffoldTests.cs`:

```csharp
namespace JibitSharp.Tests;

public class ScaffoldTests
{
    [Fact]
    public void XunitRunnerDiscoversAndRunsTests()
    {
        Assert.True(true);
    }
}
```

- [ ] **Step 5: Wire both projects into the solution**

Replace `JibitSharp.slnx` with:

```xml
<Solution>
  <Project Path="JibitSharp/JibitSharp.csproj" />
  <Project Path="JibitSharp.Tests/JibitSharp.Tests.csproj" />
</Solution>
```

- [ ] **Step 6: Run the test suite**

Run: `dotnet test JibitSharp.Tests/JibitSharp.Tests.csproj`
Expected: `Passed! - Failed: 0, Passed: 1, Skipped: 0, Total: 1`

- [ ] **Step 7: Commit**

```bash
git add JibitSharp/JibitSharp.csproj JibitSharp.Tests JibitSharp.slnx
git rm JibitSharp/Class1.cs
git commit -m "Scaffold multi-target JibitSharp project and JibitSharp.Tests"
```

---

### Task 2: OpenAPI spec normalizer — pure `SpecPatcher` transform

> **Superseded by Task 2b, inserted mid-execution.** As originally planned
> and executed, this task built `SpecPatcher` with the 4 patches described
> below, and its tests expected `Passed: 7`. During Task 10, a 5th spec
> defect was discovered (95/147 operations declared no error response at
> all — see the design spec's defect #5) and a follow-up task, **Task 2b**,
> added a 5th patch (`AddDefaultErrorResponses`) plus 2 more tests directly
> on top of this task's `SpecPatcher.cs`/`SpecPatcherTests.cs`. The final
> state has 5 patches and 10 `SpecPatcherTests`, not the 4/7 described
> below — this section is left as originally written for historical
> accuracy; see the design spec (defect #5) and commits `3885a8e`/`ee258ad`
> for what actually shipped.

**Files:**
- Create: `JibitSharp.SpecNormalizer/JibitSharp.SpecNormalizer.csproj`
- Create: `JibitSharp.SpecNormalizer/SpecPatcher.cs`
- Create: `JibitSharp.SpecNormalizer/Program.cs`
- Create: `JibitSharp.Tests/SpecNormalizer/SpecPatcherTests.cs`
- Modify: `JibitSharp.Tests/JibitSharp.Tests.csproj` (project reference + real spec file copied to test output)
- Modify: `JibitSharp.slnx`

**Interfaces:**
- Produces: `JibitSharp.SpecNormalizer.SpecPatcher.Normalize(JsonNode document) -> JsonNode`, a pure function with no I/O, applying all 4 documented spec-defect patches. `Program.cs` is a 2-arg CLI (`<input> <output>`) wrapping it with file I/O. Task 3 invokes this CLI.

- [ ] **Step 1: Create the SpecNormalizer console project**

Create `JibitSharp.SpecNormalizer/JibitSharp.SpecNormalizer.csproj`:

```xml
<Project Sdk="Microsoft.NET.Sdk">

    <PropertyGroup>
        <OutputType>Exe</OutputType>
        <TargetFramework>net10.0</TargetFramework>
        <ImplicitUsings>enable</ImplicitUsings>
        <Nullable>enable</Nullable>
        <RootNamespace>JibitSharp.SpecNormalizer</RootNamespace>
        <InvariantGlobalization>true</InvariantGlobalization>
    </PropertyGroup>

</Project>
```

Add it to `JibitSharp.slnx` (now 3 `<Project Path="..." />` entries: `JibitSharp`, `JibitSharp.Tests`, `JibitSharp.SpecNormalizer`).

- [ ] **Step 2: Write the failing tests for `SpecPatcher`**

Create `JibitSharp.Tests/SpecNormalizer/SpecPatcherTests.cs`:

```csharp
using System.Text.Json.Nodes;
using JibitSharp.SpecNormalizer;

namespace JibitSharp.Tests.SpecNormalizer;

public class SpecPatcherTests
{
    [Fact]
    public void RewritesWildcardResponseContentTypeToApplicationJson()
    {
        var document = JsonNode.Parse("""
        {
          "paths": {
            "/cobank/v1/tokens/generate": {
              "post": {
                "responses": {
                  "200": {
                    "content": {
                      "*/*": { "schema": { "$ref": "#/components/schemas/TokenResponseDTO" } }
                    }
                  }
                }
              }
            }
          }
        }
        """)!;

        var normalized = SpecPatcher.Normalize(document);

        var content = normalized["paths"]!["/cobank/v1/tokens/generate"]!["post"]!["responses"]!["200"]!["content"]!.AsObject();
        Assert.False(content.ContainsKey("*/*"));
        Assert.True(content.ContainsKey("application/json"));
        Assert.Equal("#/components/schemas/TokenResponseDTO", content["application/json"]!["schema"]!["$ref"]!.GetValue<string>());
    }

    [Fact]
    public void DoesNotOverwriteExistingApplicationJsonContent()
    {
        var document = JsonNode.Parse("""
        {
          "paths": {
            "/x": {
              "get": {
                "responses": {
                  "200": {
                    "content": {
                      "*/*": { "schema": { "type": "string" } },
                      "application/json": { "schema": { "type": "object" } }
                    }
                  }
                }
              }
            }
          }
        }
        """)!;

        var normalized = SpecPatcher.Normalize(document);

        var content = normalized["paths"]!["/x"]!["get"]!["responses"]!["200"]!["content"]!.AsObject();
        Assert.Equal("object", content["application/json"]!["schema"]!["type"]!.GetValue<string>());
    }

    [Fact]
    public void RepointsBrokenValidationExceptionRefToErrorResponse()
    {
        var document = JsonNode.Parse("""
        {
          "paths": {
            "/alpha/ocr": {
              "post": {
                "responses": {
                  "422": { "$ref": "#/components/responses/ValidationException" }
                }
              }
            }
          }
        }
        """)!;

        var normalized = SpecPatcher.Normalize(document);

        Assert.Equal(
            "#/components/responses/ErrorResponse",
            normalized["paths"]!["/alpha/ocr"]!["post"]!["responses"]!["422"]!["$ref"]!.GetValue<string>());
    }

    [Fact]
    public void AddsOcrNationalCardResponseSchemaWhenMissing()
    {
        var document = JsonNode.Parse("""{ "components": { "schemas": {} } }""")!;

        var normalized = SpecPatcher.Normalize(document);

        var schema = normalized["components"]!["schemas"]!["OcrNationalCardResponse"];
        Assert.NotNull(schema);
        Assert.NotNull(schema!["properties"]!["nationalCode"]);
        Assert.NotNull(schema["properties"]!["confidence"]);
        Assert.True(schema["additionalProperties"]!.GetValue<bool>());
    }

    [Fact]
    public void DoesNotOverwriteOcrNationalCardResponseIfAlreadyPresent()
    {
        var document = JsonNode.Parse("""
        {
          "components": {
            "schemas": {
              "OcrNationalCardResponse": { "type": "object", "properties": { "custom": { "type": "string" } } }
            }
          }
        }
        """)!;

        var normalized = SpecPatcher.Normalize(document);

        var schema = normalized["components"]!["schemas"]!["OcrNationalCardResponse"]!;
        Assert.NotNull(schema["properties"]!["custom"]);
        Assert.Null(schema["properties"]!["nationalCode"]);
    }

    [Fact]
    public void MergesCreditInquiryOneOfIntoNamedSchema()
    {
        var document = JsonNode.Parse("""
        {
          "components": {
            "schemas": {
              "CreditScoringData": { "type": "object" }
            }
          },
          "paths": {
            "/ide/v1/services/social/credit/inquiry": {
              "get": {
                "responses": {
                  "200": {
                    "content": {
                      "application/json": {
                        "schema": {
                          "oneOf": [
                            { "$ref": "#/components/schemas/CreditScoreInquiryResponse" },
                            { "$ref": "#/components/schemas/CreditScoringInquiryResponse" }
                          ]
                        }
                      }
                    }
                  }
                }
              }
            }
          }
        }
        """)!;

        var normalized = SpecPatcher.Normalize(document);

        var schema = normalized["paths"]!["/ide/v1/services/social/credit/inquiry"]!["get"]!["responses"]!["200"]!["content"]!["application/json"]!["schema"]!;
        Assert.Equal("#/components/schemas/CreditInquiryResponse", schema["$ref"]!.GetValue<string>());

        var merged = normalized["components"]!["schemas"]!["CreditInquiryResponse"]!;
        Assert.NotNull(merged["properties"]!["state"]);
        Assert.NotNull(merged["properties"]!["nationalCode"]);
        Assert.NotNull(merged["properties"]!["data"]);
    }

    [Fact]
    public void RealDocumentHasNoRemainingKnownDefectsAfterNormalization()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "TestData", "document.json");
        var document = JsonNode.Parse(File.ReadAllText(path))!;

        var normalized = SpecPatcher.Normalize(document);

        Assert.DoesNotContain("ValidationException", normalized.ToJsonString());
        Assert.NotNull(normalized["components"]!["schemas"]!["OcrNationalCardResponse"]);
        Assert.NotNull(normalized["components"]!["schemas"]!["CreditInquiryResponse"]);
        Assert.Equal(
            "#/components/schemas/CreditInquiryResponse",
            normalized["paths"]!["/ide/v1/services/social/credit/inquiry"]!["get"]!["responses"]!["200"]!["content"]!["application/json"]!["schema"]!["$ref"]!.GetValue<string>());
    }
}
```

Add to `JibitSharp.Tests/JibitSharp.Tests.csproj`, inside a new `<ItemGroup>`:

```xml
    <ItemGroup>
        <ProjectReference Include="..\JibitSharp.SpecNormalizer\JibitSharp.SpecNormalizer.csproj" />
    </ItemGroup>

    <ItemGroup>
        <None Include="..\openapi\document.json" Link="TestData\document.json" CopyToOutputDirectory="PreserveNewest" />
    </ItemGroup>
```

- [ ] **Step 3: Run the tests to verify they fail**

Run: `dotnet test JibitSharp.Tests/JibitSharp.Tests.csproj --filter FullyQualifiedName~SpecPatcherTests`
Expected: FAIL — compile error, `SpecPatcher` does not exist.

- [ ] **Step 4: Implement `SpecPatcher`**

Create `JibitSharp.SpecNormalizer/SpecPatcher.cs`:

```csharp
using System.Text.Json.Nodes;

namespace JibitSharp.SpecNormalizer;

public static class SpecPatcher
{
    private static readonly string[] HttpMethods = { "get", "post", "put", "delete", "patch", "options", "head", "trace" };

    public static JsonNode Normalize(JsonNode document)
    {
        var root = document.AsObject();
        RewriteWildcardContentTypes(root);
        RepointValidationExceptionRefs(root);
        AddOcrNationalCardResponseSchema(root);
        MergeCreditInquiryOneOf(root);
        return root;
    }

    private static void RewriteWildcardContentTypes(JsonObject root)
    {
        ForEachResponse(root, response =>
        {
            if (response["content"] is not JsonObject content) return;
            if (content.ContainsKey("*/*") && !content.ContainsKey("application/json"))
            {
                var wildcardSchema = content["*/*"];
                content.Remove("*/*");
                content.Add("application/json", wildcardSchema);
            }
        });
    }

    private static void RepointValidationExceptionRefs(JsonObject root)
    {
        ForEachResponse(root, response =>
        {
            if (response["$ref"] is JsonValue refValue &&
                refValue.TryGetValue(out string? refString) &&
                refString == "#/components/responses/ValidationException")
            {
                response["$ref"] = "#/components/responses/ErrorResponse";
            }
        });
    }

    private static void AddOcrNationalCardResponseSchema(JsonObject root)
    {
        var schemas = GetOrCreateSchemas(root);
        if (schemas.ContainsKey("OcrNationalCardResponse")) return;

        schemas["OcrNationalCardResponse"] = new JsonObject
        {
            ["type"] = "object",
            ["additionalProperties"] = true,
            ["properties"] = new JsonObject
            {
                ["firstName"] = new JsonObject { ["type"] = new JsonArray("string", "null") },
                ["lastName"] = new JsonObject { ["type"] = new JsonArray("string", "null") },
                ["nationalCode"] = new JsonObject { ["type"] = new JsonArray("string", "null") },
                ["confidence"] = new JsonObject { ["type"] = new JsonArray("number", "null"), ["format"] = "double" },
            },
        };
    }

    private static void MergeCreditInquiryOneOf(JsonObject root)
    {
        var schemas = GetOrCreateSchemas(root);
        if (!schemas.ContainsKey("CreditInquiryResponse"))
        {
            schemas["CreditInquiryResponse"] = new JsonObject
            {
                ["type"] = "object",
                ["properties"] = new JsonObject
                {
                    ["state"] = new JsonObject { ["type"] = new JsonArray("string", "null") },
                    ["nationalCode"] = new JsonObject { ["type"] = new JsonArray("string", "null") },
                    ["data"] = new JsonObject { ["$ref"] = "#/components/schemas/CreditScoringData" },
                },
            };
        }

        var response = root["paths"]?["/ide/v1/services/social/credit/inquiry"]?["get"]?["responses"]?["200"]?["content"]?["application/json"] as JsonObject;
        if (response is not null)
        {
            response["schema"] = new JsonObject { ["$ref"] = "#/components/schemas/CreditInquiryResponse" };
        }
    }

    private static JsonObject GetOrCreateSchemas(JsonObject root)
    {
        if (root["components"] is not JsonObject components)
        {
            components = new JsonObject();
            root["components"] = components;
        }
        if (components["schemas"] is not JsonObject schemas)
        {
            schemas = new JsonObject();
            components["schemas"] = schemas;
        }
        return schemas;
    }

    private static void ForEachResponse(JsonObject root, Action<JsonObject> action)
    {
        if (root["paths"] is not JsonObject paths) return;
        foreach (var pathProperty in paths)
        {
            if (pathProperty.Value is not JsonObject pathItem) continue;
            foreach (var method in HttpMethods)
            {
                if (pathItem[method] is not JsonObject operation) continue;
                if (operation["responses"] is not JsonObject responses) continue;
                foreach (var responseProperty in responses)
                {
                    if (responseProperty.Value is JsonObject response)
                    {
                        action(response);
                    }
                }
            }
        }
    }
}
```

- [ ] **Step 5: Run the tests to verify they pass**

Run: `dotnet test JibitSharp.Tests/JibitSharp.Tests.csproj --filter FullyQualifiedName~SpecPatcherTests`
Expected: `Passed! - Failed: 0, Passed: 7, Skipped: 0, Total: 7`

- [ ] **Step 6: Write the CLI wrapper**

Create `JibitSharp.SpecNormalizer/Program.cs`:

```csharp
using System.Text.Json;
using System.Text.Json.Nodes;
using JibitSharp.SpecNormalizer;

if (args.Length != 2)
{
    Console.Error.WriteLine("Usage: JibitSharp.SpecNormalizer <input-openapi.json> <output-openapi.json>");
    return 1;
}

var inputPath = args[0];
var outputPath = args[1];

var document = JsonNode.Parse(File.ReadAllText(inputPath))
    ?? throw new InvalidDataException($"'{inputPath}' did not contain a valid JSON document.");

var normalized = SpecPatcher.Normalize(document);

var options = new JsonSerializerOptions { WriteIndented = true };
File.WriteAllText(outputPath, normalized.ToJsonString(options));

Console.WriteLine($"Normalized '{inputPath}' -> '{outputPath}'.");
return 0;
```

- [ ] **Step 7: Verify the CLI runs against the real vendored spec**

Run: `dotnet run --project JibitSharp.SpecNormalizer -- openapi/document.json /tmp/normalize-check.json`
Expected: `Normalized 'openapi/document.json' -> '/tmp/normalize-check.json'.` and `/tmp/normalize-check.json` exists and is valid JSON (`python3 -c "import json; json.load(open('/tmp/normalize-check.json'))"` exits 0).

- [ ] **Step 8: Commit**

```bash
git add JibitSharp.SpecNormalizer JibitSharp.Tests JibitSharp.slnx
git commit -m "Add SpecPatcher: normalizes the 4 known OpenAPI spec defects"
```

---

### Task 3: Run the codegen pipeline and commit the generated client

**Files:**
- Modify: `JibitSharp/JibitSharp.csproj` (add `Microsoft.Kiota.Bundle` package reference)
- Create: `scripts/generate.sh`
- Create: `JibitSharp/Generated/**` (Kiota output; ~370 files, not hand-edited)

**Interfaces:**
- Produces: `JibitSharp.Generated.JibitApiClient` and everything under `JibitSharp.Generated.Models`/`JibitSharp.Generated.{Alpha,Cobank,Directdebit,Ide,Mzahub,Ppg,Pulse}`, which every later task depends on.

- [ ] **Step 1: Add the Kiota runtime package to the SDK project**

In `JibitSharp/JibitSharp.csproj`, add before the closing `</Project>`:

```xml
    <ItemGroup>
        <PackageReference Include="Microsoft.Kiota.Bundle" Version="2.0.0" />
    </ItemGroup>
```

- [ ] **Step 2: Write the generation script**

Create `scripts/generate.sh` (make it executable: `chmod +x scripts/generate.sh`):

```bash
#!/usr/bin/env bash
set -euo pipefail

REPO_ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
KIOTA_VERSION="1.34.1"

if ! command -v kiota >/dev/null 2>&1; then
    echo "Installing Microsoft.OpenApi.Kiota ${KIOTA_VERSION}..."
    dotnet tool install --global Microsoft.OpenApi.Kiota --version "${KIOTA_VERSION}"
fi

dotnet run --project "${REPO_ROOT}/JibitSharp.SpecNormalizer" -- \
    "${REPO_ROOT}/openapi/document.json" \
    "${REPO_ROOT}/openapi/document.normalized.json"

kiota generate \
    --openapi "${REPO_ROOT}/openapi/document.normalized.json" \
    --language csharp \
    --class-name JibitApiClient \
    --namespace-name JibitSharp.Generated \
    --output "${REPO_ROOT}/JibitSharp/Generated" \
    --exclude-backward-compatible \
    --clean-output

echo "Generated client written to JibitSharp/Generated."
```

- [ ] **Step 3: Run it**

Run: `./scripts/generate.sh`
Expected: ends with `Generated client written to JibitSharp/Generated.`; `JibitSharp/Generated/JibitApiClient.cs` and `JibitSharp/Generated/Models/Error.cs` now exist.

- [ ] **Step 4: Verify the whole solution builds**

Run: `dotnet build`
Expected: `Build succeeded.` with 0 errors across all 3 projects.

- [ ] **Step 5: Verify the normalization actually reached the generated code**

Run: `grep -c "Task<Stream" JibitSharp/Generated/Cobank/V1/Tokens/Generate/GenerateRequestBuilder.cs || true`
Expected: `0` (the token endpoint is now typed, not `Stream`, confirming defect #1's fix took effect).

Run: `grep -rn "class OcrNationalCardResponse" JibitSharp/Generated/Models/OcrNationalCardResponse.cs`
Expected: 1 match (defect #3's fix produced a real generated model).

- [ ] **Step 6: Commit**

```bash
git add JibitSharp/JibitSharp.csproj JibitSharp/Generated scripts/generate.sh
git commit -m "Generate JibitSharp.Generated client from the normalized OpenAPI spec"
```

---

### Task 4: `TokenStore` — generic token cache with single-flight refresh

**Files:**
- Create: `JibitSharp/Auth/JibitTokenSet.cs`
- Create: `JibitSharp/Auth/ITokenStore.cs`
- Create: `JibitSharp/Auth/TokenStore.cs`
- Test: `JibitSharp.Tests/Auth/TokenStoreTests.cs`

**Interfaces:**
- Consumes: nothing from earlier tasks (pure BCL).
- Produces: `JibitTokenSet(string AccessToken, string RefreshToken, DateTimeOffset? ExpiresAt)`; `ITokenStore { ValueTask<string> GetAccessTokenAsync(CancellationToken); Task<string> ForceRefreshAsync(string failedAccessToken, CancellationToken); }`; `TokenStore(Func<CancellationToken, Task<JibitTokenSet>> generate, Func<JibitTokenSet, CancellationToken, Task<JibitTokenSet>> refresh, TimeSpan? refreshMargin = null)`. Task 5, 6, 7 all depend on `ITokenStore`/`TokenStore`.

- [ ] **Step 1: Write the failing tests**

Create `JibitSharp.Tests/Auth/TokenStoreTests.cs`:

```csharp
using JibitSharp.Auth;

namespace JibitSharp.Tests.Auth;

public class TokenStoreTests
{
    [Fact]
    public async Task GetAccessTokenAsync_GeneratesOnFirstCall()
    {
        var generateCalls = 0;
        var store = new TokenStore(
            generate: _ => { generateCalls++; return Task.FromResult(new JibitTokenSet("access-1", "refresh-1", null)); },
            refresh: (_, _) => throw new InvalidOperationException("refresh should not be called"));

        var token = await store.GetAccessTokenAsync(CancellationToken.None);

        Assert.Equal("access-1", token);
        Assert.Equal(1, generateCalls);
    }

    [Fact]
    public async Task GetAccessTokenAsync_ReturnsCachedTokenWithoutExpiry()
    {
        var generateCalls = 0;
        var store = new TokenStore(
            generate: _ => { generateCalls++; return Task.FromResult(new JibitTokenSet("access-1", "refresh-1", null)); },
            refresh: (_, _) => throw new InvalidOperationException("refresh should not be called"));

        await store.GetAccessTokenAsync(CancellationToken.None);
        var second = await store.GetAccessTokenAsync(CancellationToken.None);

        Assert.Equal("access-1", second);
        Assert.Equal(1, generateCalls);
    }

    [Fact]
    public async Task GetAccessTokenAsync_RefreshesWhenPastExpiry()
    {
        var refreshCalls = 0;
        var store = new TokenStore(
            generate: _ => Task.FromResult(new JibitTokenSet("access-1", "refresh-1", DateTimeOffset.UtcNow.AddSeconds(-1))),
            refresh: (_, _) => { refreshCalls++; return Task.FromResult(new JibitTokenSet("access-2", "refresh-2", DateTimeOffset.UtcNow.AddMinutes(5))); });

        await store.GetAccessTokenAsync(CancellationToken.None);
        var second = await store.GetAccessTokenAsync(CancellationToken.None);

        Assert.Equal("access-2", second);
        Assert.Equal(1, refreshCalls);
    }

    [Fact]
    public async Task GetAccessTokenAsync_SingleFlightsConcurrentCallers()
    {
        var generateCalls = 0;
        var store = new TokenStore(
            generate: async ct =>
            {
                Interlocked.Increment(ref generateCalls);
                await Task.Delay(50, ct);
                return new JibitTokenSet("access-1", "refresh-1", null);
            },
            refresh: (_, _) => throw new InvalidOperationException("refresh should not be called"));

        var tasks = Enumerable.Range(0, 10).Select(_ => store.GetAccessTokenAsync(CancellationToken.None).AsTask());
        var tokens = await Task.WhenAll(tasks);

        Assert.All(tokens, t => Assert.Equal("access-1", t));
        Assert.Equal(1, generateCalls);
    }

    [Fact]
    public async Task ForceRefreshAsync_RefreshesWhenCachedTokenMatchesFailedToken()
    {
        var refreshCalls = 0;
        var store = new TokenStore(
            generate: _ => Task.FromResult(new JibitTokenSet("access-1", "refresh-1", null)),
            refresh: (_, _) => { refreshCalls++; return Task.FromResult(new JibitTokenSet("access-2", "refresh-2", null)); });

        await store.GetAccessTokenAsync(CancellationToken.None);
        var refreshed = await store.ForceRefreshAsync("access-1", CancellationToken.None);

        Assert.Equal("access-2", refreshed);
        Assert.Equal(1, refreshCalls);
    }

    [Fact]
    public async Task ForceRefreshAsync_SkipsRedundantRefreshWhenTokenAlreadyRotated()
    {
        var refreshCalls = 0;
        var store = new TokenStore(
            generate: _ => Task.FromResult(new JibitTokenSet("access-1", "refresh-1", null)),
            refresh: (_, _) => { refreshCalls++; return Task.FromResult(new JibitTokenSet("access-2", "refresh-2", null)); });

        await store.GetAccessTokenAsync(CancellationToken.None);
        await store.ForceRefreshAsync("access-1", CancellationToken.None);
        var result = await store.ForceRefreshAsync("access-1", CancellationToken.None);

        Assert.Equal("access-2", result);
        Assert.Equal(1, refreshCalls);
    }
}
```

- [ ] **Step 2: Run to verify it fails**

Run: `dotnet test JibitSharp.Tests/JibitSharp.Tests.csproj --filter FullyQualifiedName~TokenStoreTests`
Expected: FAIL — compile error, `JibitSharp.Auth` types do not exist.

- [ ] **Step 3: Implement `JibitTokenSet`, `ITokenStore`, `TokenStore`**

Create `JibitSharp/Auth/JibitTokenSet.cs`:

```csharp
namespace JibitSharp.Auth;

public sealed record JibitTokenSet(string AccessToken, string RefreshToken, DateTimeOffset? ExpiresAt);
```

Create `JibitSharp/Auth/ITokenStore.cs`:

```csharp
namespace JibitSharp.Auth;

public interface ITokenStore
{
    ValueTask<string> GetAccessTokenAsync(CancellationToken cancellationToken);

    Task<string> ForceRefreshAsync(string failedAccessToken, CancellationToken cancellationToken);
}
```

Create `JibitSharp/Auth/TokenStore.cs`:

```csharp
namespace JibitSharp.Auth;

public sealed class TokenStore : ITokenStore, IDisposable
{
    private readonly Func<CancellationToken, Task<JibitTokenSet>> _generate;
    private readonly Func<JibitTokenSet, CancellationToken, Task<JibitTokenSet>> _refresh;
    private readonly TimeSpan _refreshMargin;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private JibitTokenSet? _current;

    public TokenStore(
        Func<CancellationToken, Task<JibitTokenSet>> generate,
        Func<JibitTokenSet, CancellationToken, Task<JibitTokenSet>> refresh,
        TimeSpan? refreshMargin = null)
    {
        _generate = generate ?? throw new ArgumentNullException(nameof(generate));
        _refresh = refresh ?? throw new ArgumentNullException(nameof(refresh));
        _refreshMargin = refreshMargin ?? TimeSpan.FromSeconds(30);
    }

    public async ValueTask<string> GetAccessTokenAsync(CancellationToken cancellationToken)
    {
        var current = _current;
        if (current is not null && !IsExpiring(current))
        {
            return current.AccessToken;
        }

        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            current = _current;
            if (current is not null && !IsExpiring(current))
            {
                return current.AccessToken;
            }

            var next = current is null
                ? await _generate(cancellationToken).ConfigureAwait(false)
                : await _refresh(current, cancellationToken).ConfigureAwait(false);
            _current = next;
            return next.AccessToken;
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<string> ForceRefreshAsync(string failedAccessToken, CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var current = _current;
            if (current is not null && current.AccessToken != failedAccessToken)
            {
                return current.AccessToken;
            }

            var next = current is null
                ? await _generate(cancellationToken).ConfigureAwait(false)
                : await _refresh(current, cancellationToken).ConfigureAwait(false);
            _current = next;
            return next.AccessToken;
        }
        finally
        {
            _gate.Release();
        }
    }

    private bool IsExpiring(JibitTokenSet tokenSet)
        => tokenSet.ExpiresAt is { } expiresAt && DateTimeOffset.UtcNow >= expiresAt - _refreshMargin;

    public void Dispose() => _gate.Dispose();
}
```

- [ ] **Step 4: Run to verify it passes**

Run: `dotnet test JibitSharp.Tests/JibitSharp.Tests.csproj --filter FullyQualifiedName~TokenStoreTests`
Expected: `Passed! - Failed: 0, Passed: 6, Skipped: 0, Total: 6`

- [ ] **Step 5: Commit**

```bash
git add JibitSharp/Auth JibitSharp.Tests/Auth/TokenStoreTests.cs
git commit -m "Add TokenStore: generic single-flight token cache"
```

---

### Task 5: `ModuleAuthBinding` and `JibitAuthenticationProvider`

**Files:**
- Create: `JibitSharp/Auth/ModuleAuthBinding.cs`
- Create: `JibitSharp/Auth/JibitAuthenticationProvider.cs`
- Test: `JibitSharp.Tests/Auth/JibitAuthenticationProviderTests.cs`

**Interfaces:**
- Consumes: `ITokenStore` (Task 4).
- Produces: `ModuleAuthBinding(string PathPrefix, bool RequiresCredentials, ITokenStore? TokenStore, IReadOnlyList<string> TokenEndpointPathSuffixes)`; `JibitAuthenticationProvider(IReadOnlyList<ModuleAuthBinding> bindings) : IAuthenticationProvider`. Task 6, 7, 8, 9, 10 all depend on `ModuleAuthBinding`.

- [ ] **Step 1: Write the failing tests**

Create `JibitSharp.Tests/Auth/JibitAuthenticationProviderTests.cs`:

```csharp
using Microsoft.Kiota.Abstractions;
using JibitSharp.Auth;

namespace JibitSharp.Tests.Auth;

public class JibitAuthenticationProviderTests
{
    private sealed class FakeTokenStore : ITokenStore
    {
        private readonly string _token;
        public int CallCount { get; private set; }

        public FakeTokenStore(string token) => _token = token;

        public ValueTask<string> GetAccessTokenAsync(CancellationToken cancellationToken)
        {
            CallCount++;
            return ValueTask.FromResult(_token);
        }

        public Task<string> ForceRefreshAsync(string failedAccessToken, CancellationToken cancellationToken)
            => Task.FromResult(_token);
    }

    private static RequestInformation CreateRequest(string urlTemplate)
        => new(Method.POST, urlTemplate, new Dictionary<string, object>());

    [Fact]
    public async Task DoesNotInjectHeaderForAlphaModule()
    {
        var bindings = new List<ModuleAuthBinding>
        {
            new("/alpha/", false, null, Array.Empty<string>()),
        };
        var provider = new JibitAuthenticationProvider(bindings);
        var request = CreateRequest("{+baseurl}/alpha/ocr");

        await provider.AuthenticateRequestAsync(request);

        Assert.False(request.Headers.ContainsKey("Authorization"));
    }

    [Fact]
    public async Task InjectsBearerTokenForCredentialedModule()
    {
        var tokenStore = new FakeTokenStore("token-123");
        var bindings = new List<ModuleAuthBinding>
        {
            new("/cobank/", true, tokenStore, new[] { "/cobank/v1/tokens/generate", "/cobank/v1/tokens/refresh" }),
        };
        var provider = new JibitAuthenticationProvider(bindings);
        var request = CreateRequest("{+baseurl}/cobank/v1/orders/settlement");

        await provider.AuthenticateRequestAsync(request);

        Assert.Equal("Bearer token-123", request.Headers["Authorization"].Single());
    }

    [Fact]
    public async Task SkipsInjectionForTheModulesOwnTokenEndpoint()
    {
        var tokenStore = new FakeTokenStore("token-123");
        var bindings = new List<ModuleAuthBinding>
        {
            new("/cobank/", true, tokenStore, new[] { "/cobank/v1/tokens/generate", "/cobank/v1/tokens/refresh" }),
        };
        var provider = new JibitAuthenticationProvider(bindings);
        var request = CreateRequest("{+baseurl}/cobank/v1/tokens/generate");

        await provider.AuthenticateRequestAsync(request);

        Assert.False(request.Headers.ContainsKey("Authorization"));
        Assert.Equal(0, tokenStore.CallCount);
    }

    [Fact]
    public async Task ThrowsWhenCredentialedModuleHasNoTokenStoreConfigured()
    {
        var bindings = new List<ModuleAuthBinding>
        {
            new("/cobank/", true, null, new[] { "/cobank/v1/tokens/generate", "/cobank/v1/tokens/refresh" }),
        };
        var provider = new JibitAuthenticationProvider(bindings);
        var request = CreateRequest("{+baseurl}/cobank/v1/orders/settlement");

        await Assert.ThrowsAsync<InvalidOperationException>(() => provider.AuthenticateRequestAsync(request));
    }

    [Fact]
    public async Task ThrowsForUnrecognizedModule()
    {
        var provider = new JibitAuthenticationProvider(new List<ModuleAuthBinding>());
        var request = CreateRequest("{+baseurl}/unknown/thing");

        await Assert.ThrowsAsync<InvalidOperationException>(() => provider.AuthenticateRequestAsync(request));
    }
}
```

- [ ] **Step 2: Run to verify it fails**

Run: `dotnet test JibitSharp.Tests/JibitSharp.Tests.csproj --filter FullyQualifiedName~JibitAuthenticationProviderTests`
Expected: FAIL — compile error, `ModuleAuthBinding`/`JibitAuthenticationProvider` do not exist.

- [ ] **Step 3: Implement**

Create `JibitSharp/Auth/ModuleAuthBinding.cs`:

```csharp
namespace JibitSharp.Auth;

public sealed record ModuleAuthBinding(
    string PathPrefix,
    bool RequiresCredentials,
    ITokenStore? TokenStore,
    IReadOnlyList<string> TokenEndpointPathSuffixes);
```

Create `JibitSharp/Auth/JibitAuthenticationProvider.cs`:

```csharp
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
```

- [ ] **Step 4: Run to verify it passes**

Run: `dotnet test JibitSharp.Tests/JibitSharp.Tests.csproj --filter FullyQualifiedName~JibitAuthenticationProviderTests`
Expected: `Passed! - Failed: 0, Passed: 5, Skipped: 0, Total: 5`

- [ ] **Step 5: Commit**

```bash
git add JibitSharp/Auth/ModuleAuthBinding.cs JibitSharp/Auth/JibitAuthenticationProvider.cs JibitSharp.Tests/Auth/JibitAuthenticationProviderTests.cs
git commit -m "Add JibitAuthenticationProvider: URL-prefix-routed token injection"
```

---

### Task 6: `TokenRefreshHandler` and the `FakeHttpMessageHandler` test helper

**Files:**
- Create: `JibitSharp/Auth/TokenRefreshHandler.cs`
- Create: `JibitSharp.Tests/TestSupport/FakeHttpMessageHandler.cs`
- Test: `JibitSharp.Tests/Auth/TokenRefreshHandlerTests.cs`

**Interfaces:**
- Consumes: `ModuleAuthBinding`, `ITokenStore` (Task 4, 5).
- Produces: `TokenRefreshHandler(IReadOnlyList<ModuleAuthBinding> bindings) : DelegatingHandler`; `JibitSharp.Tests.TestSupport.FakeHttpMessageHandler(Func<HttpRequestMessage, Task<HttpResponseMessage>> responder)` with a public `List<HttpRequestMessage> Requests`. Task 7, 8, 9, 10 all use `FakeHttpMessageHandler`.

- [ ] **Step 1: Write the test-support fake and the failing tests**

Create `JibitSharp.Tests/TestSupport/FakeHttpMessageHandler.cs`:

```csharp
namespace JibitSharp.Tests.TestSupport;

public sealed class FakeHttpMessageHandler : HttpMessageHandler
{
    private readonly Func<HttpRequestMessage, Task<HttpResponseMessage>> _responder;

    public FakeHttpMessageHandler(Func<HttpRequestMessage, Task<HttpResponseMessage>> responder)
    {
        _responder = responder;
    }

    public List<HttpRequestMessage> Requests { get; } = new();

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        Requests.Add(request);
        return await _responder(request).ConfigureAwait(false);
    }
}
```

Create `JibitSharp.Tests/Auth/TokenRefreshHandlerTests.cs`:

```csharp
using System.Net;
using System.Net.Http.Headers;
using JibitSharp.Auth;
using JibitSharp.Tests.TestSupport;

namespace JibitSharp.Tests.Auth;

public class TokenRefreshHandlerTests
{
    private sealed class RecordingTokenStore : ITokenStore
    {
        public int ForceRefreshCalls { get; private set; }
        public string? LastFailedToken { get; private set; }

        public ValueTask<string> GetAccessTokenAsync(CancellationToken cancellationToken)
            => ValueTask.FromResult("unused");

        public Task<string> ForceRefreshAsync(string failedAccessToken, CancellationToken cancellationToken)
        {
            ForceRefreshCalls++;
            LastFailedToken = failedAccessToken;
            return Task.FromResult("new-token");
        }
    }

    private static HttpClient CreateClient(FakeHttpMessageHandler inner, IReadOnlyList<ModuleAuthBinding> bindings)
    {
        var refreshHandler = new TokenRefreshHandler(bindings) { InnerHandler = inner };
        return new HttpClient(refreshHandler);
    }

    private static HttpRequestMessage CreateSignedRequest(string token)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, "https://napi.jibit.ir/cobank/v1/orders/settlement");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return request;
    }

    [Fact]
    public async Task RetriesOnceWithNewTokenAfter401()
    {
        var callCount = 0;
        var inner = new FakeHttpMessageHandler(_ =>
        {
            callCount++;
            var status = callCount == 1 ? HttpStatusCode.Unauthorized : HttpStatusCode.OK;
            return Task.FromResult(new HttpResponseMessage(status));
        });
        var tokenStore = new RecordingTokenStore();
        var bindings = new List<ModuleAuthBinding> { new("/cobank/", true, tokenStore, Array.Empty<string>()) };
        var client = CreateClient(inner, bindings);

        var response = await client.SendAsync(CreateSignedRequest("old-token"));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(2, inner.Requests.Count);
        Assert.Equal(1, tokenStore.ForceRefreshCalls);
        Assert.Equal("old-token", tokenStore.LastFailedToken);
        Assert.Equal("new-token", inner.Requests[1].Headers.Authorization!.Parameter);
    }

    [Fact]
    public async Task DoesNotRetryWhenResponseIsNotUnauthorized()
    {
        var inner = new FakeHttpMessageHandler(_ => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)));
        var tokenStore = new RecordingTokenStore();
        var bindings = new List<ModuleAuthBinding> { new("/cobank/", true, tokenStore, Array.Empty<string>()) };
        var client = CreateClient(inner, bindings);

        await client.SendAsync(CreateSignedRequest("old-token"));

        Assert.Single(inner.Requests);
        Assert.Equal(0, tokenStore.ForceRefreshCalls);
    }

    [Fact]
    public async Task DoesNotRetryASecondTimeWhenStillUnauthorizedAfterRefresh()
    {
        var inner = new FakeHttpMessageHandler(_ => Task.FromResult(new HttpResponseMessage(HttpStatusCode.Unauthorized)));
        var tokenStore = new RecordingTokenStore();
        var bindings = new List<ModuleAuthBinding> { new("/cobank/", true, tokenStore, Array.Empty<string>()) };
        var client = CreateClient(inner, bindings);

        var response = await client.SendAsync(CreateSignedRequest("old-token"));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal(2, inner.Requests.Count);
        Assert.Equal(1, tokenStore.ForceRefreshCalls);
    }
}
```

- [ ] **Step 2: Run to verify it fails**

Run: `dotnet test JibitSharp.Tests/JibitSharp.Tests.csproj --filter FullyQualifiedName~TokenRefreshHandlerTests`
Expected: FAIL — compile error, `TokenRefreshHandler` does not exist.

- [ ] **Step 3: Implement `TokenRefreshHandler`**

Create `JibitSharp/Auth/TokenRefreshHandler.cs`:

```csharp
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
```

- [ ] **Step 4: Run to verify it passes**

Run: `dotnet test JibitSharp.Tests/JibitSharp.Tests.csproj --filter FullyQualifiedName~TokenRefreshHandlerTests`
Expected: `Passed! - Failed: 0, Passed: 3, Skipped: 0, Total: 3`

- [ ] **Step 5: Commit**

```bash
git add JibitSharp/Auth/TokenRefreshHandler.cs JibitSharp.Tests/TestSupport JibitSharp.Tests/Auth/TokenRefreshHandlerTests.cs
git commit -m "Add TokenRefreshHandler: reactive 401 refresh-and-retry"
```

---

### Task 7: `JibitCredentials`, `JibitClientOptions`, `ModuleAuthBindingFactory`

**Files:**
- Create: `JibitSharp/Auth/JibitCredentials.cs`
- Create: `JibitSharp/JibitClientOptions.cs`
- Create: `JibitSharp/Auth/ModuleAuthBindingFactory.cs`
- Test: `JibitSharp.Tests/Auth/ModuleAuthBindingFactoryTests.cs`

**Interfaces:**
- Consumes: `JibitApiClient` and its `Models` (Task 3); `TokenStore`, `ModuleAuthBinding` (Task 4, 5); `FakeHttpMessageHandler` (Task 6).
- Produces: `JibitCredentials(string ApiKey, string SecretKey)`; `JibitClientOptions { string BaseUrl; JibitCredentials? Cobank, Ppg, Ide, Directdebit, Pulse, Mzahub; }`; `ModuleAuthBindingFactory.Create(JibitClientOptions options, Func<JibitApiClient> client) -> IReadOnlyList<ModuleAuthBinding>`. Task 8 and 9 depend on all three.

- [ ] **Step 1: Write the failing tests**

Create `JibitSharp.Tests/Auth/ModuleAuthBindingFactoryTests.cs`:

```csharp
using System.Net;
using System.Text;
using JibitSharp.Auth;
using JibitSharp.Generated;
using JibitSharp.Tests.TestSupport;
using Microsoft.Kiota.Abstractions.Authentication;
using Microsoft.Kiota.Http.HttpClientLibrary;

namespace JibitSharp.Tests.Auth;

public class ModuleAuthBindingFactoryTests
{
    private static (JibitApiClient Client, FakeHttpMessageHandler Handler) CreateClient(Func<HttpRequestMessage, Task<HttpResponseMessage>> responder)
    {
        var handler = new FakeHttpMessageHandler(responder);
        var httpClient = new HttpClient(handler);
        var adapter = new HttpClientRequestAdapter(new AnonymousAuthenticationProvider(), httpClient: httpClient)
        {
            BaseUrl = "https://napi.jibit.ir",
        };
        return (new JibitApiClient(adapter), handler);
    }

    private static HttpResponseMessage JsonResponse(string json)
        => new(HttpStatusCode.OK) { Content = new StringContent(json, Encoding.UTF8, "application/json") };

    [Fact]
    public async Task CobankBinding_GeneratesTokenOnFirstCall()
    {
        var (jibitClient, handler) = CreateClient(_ => Task.FromResult(JsonResponse("""{"accessToken":"access-1","refreshToken":"refresh-1"}""")));

        var options = new JibitClientOptions { Cobank = new JibitCredentials("key", "secret") };
        var bindings = ModuleAuthBindingFactory.Create(options, () => jibitClient);
        var cobankBinding = bindings.Single(b => b.PathPrefix == "/cobank/");

        var token = await cobankBinding.TokenStore!.GetAccessTokenAsync(CancellationToken.None);

        Assert.Equal("access-1", token);
        Assert.Single(handler.Requests);
        Assert.Equal("/cobank/v1/tokens/generate", handler.Requests[0].RequestUri!.AbsolutePath);
    }

    [Fact]
    public void AlphaBinding_HasNoTokenStoreAndDoesNotRequireCredentials()
    {
        var (jibitClient, _) = CreateClient(_ => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)));
        var bindings = ModuleAuthBindingFactory.Create(new JibitClientOptions(), () => jibitClient);

        var alphaBinding = bindings.Single(b => b.PathPrefix == "/alpha/");

        Assert.False(alphaBinding.RequiresCredentials);
        Assert.Null(alphaBinding.TokenStore);
    }

    [Fact]
    public void ModuleWithoutConfiguredCredentials_HasNullTokenStoreButRequiresCredentials()
    {
        var (jibitClient, _) = CreateClient(_ => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)));
        var bindings = ModuleAuthBindingFactory.Create(new JibitClientOptions(), () => jibitClient);

        var ppgBinding = bindings.Single(b => b.PathPrefix == "/ppg/");

        Assert.True(ppgBinding.RequiresCredentials);
        Assert.Null(ppgBinding.TokenStore);
    }

    [Fact]
    public async Task MzahubBinding_ProactivelyRefreshesBeforeExpiry()
    {
        var callCount = 0;
        var (jibitClient, handler) = CreateClient(_ =>
        {
            callCount++;
            var body = callCount == 1
                ? """{"accessToken":"access-1","refreshToken":"refresh-1","expiresIn":-10}"""
                : """{"accessToken":"access-2","refreshToken":"refresh-2","expiresIn":3600}""";
            return Task.FromResult(JsonResponse(body));
        });

        var options = new JibitClientOptions { Mzahub = new JibitCredentials("key", "secret") };
        var bindings = ModuleAuthBindingFactory.Create(options, () => jibitClient);
        var mzahubBinding = bindings.Single(b => b.PathPrefix == "/mzahub/");

        var first = await mzahubBinding.TokenStore!.GetAccessTokenAsync(CancellationToken.None);
        var second = await mzahubBinding.TokenStore!.GetAccessTokenAsync(CancellationToken.None);

        Assert.Equal("access-1", first);
        Assert.Equal("access-2", second);
        Assert.Equal(2, handler.Requests.Count);
        Assert.Equal("/mzahub/v1/auth/login", handler.Requests[0].RequestUri!.AbsolutePath);
        Assert.Equal("/mzahub/v1/auth/refresh", handler.Requests[1].RequestUri!.AbsolutePath);
    }
}
```

- [ ] **Step 2: Run to verify it fails**

Run: `dotnet test JibitSharp.Tests/JibitSharp.Tests.csproj --filter FullyQualifiedName~ModuleAuthBindingFactoryTests`
Expected: FAIL — compile error, `JibitCredentials`/`JibitClientOptions`/`ModuleAuthBindingFactory` do not exist.

- [ ] **Step 3: Implement**

Create `JibitSharp/Auth/JibitCredentials.cs`:

```csharp
namespace JibitSharp.Auth;

public sealed record JibitCredentials(string ApiKey, string SecretKey);
```

Create `JibitSharp/JibitClientOptions.cs`:

```csharp
using JibitSharp.Auth;

namespace JibitSharp;

public sealed class JibitClientOptions
{
    public string BaseUrl { get; set; } = "https://napi.jibit.ir";

    public JibitCredentials? Cobank { get; set; }
    public JibitCredentials? Ppg { get; set; }
    public JibitCredentials? Ide { get; set; }
    public JibitCredentials? Directdebit { get; set; }
    public JibitCredentials? Pulse { get; set; }
    public JibitCredentials? Mzahub { get; set; }
}
```

Create `JibitSharp/Auth/ModuleAuthBindingFactory.cs`:

```csharp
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
```

- [ ] **Step 4: Run to verify it passes**

Run: `dotnet test JibitSharp.Tests/JibitSharp.Tests.csproj --filter FullyQualifiedName~ModuleAuthBindingFactoryTests`
Expected: `Passed! - Failed: 0, Passed: 4, Skipped: 0, Total: 4`

- [ ] **Step 5: Commit**

```bash
git add JibitSharp/Auth/JibitCredentials.cs JibitSharp/JibitClientOptions.cs JibitSharp/Auth/ModuleAuthBindingFactory.cs JibitSharp.Tests/Auth/ModuleAuthBindingFactoryTests.cs
git commit -m "Wire per-module TokenStore instances to the generated token endpoints"
```

---

### Task 8: `JibitClient` composition root and `JibitApiException` alias

**Files:**
- Create: `JibitSharp/GlobalUsings.cs`
- Create: `JibitSharp/JibitClient.cs`
- Test: `JibitSharp.Tests/JibitClientTests.cs`

**Interfaces:**
- Consumes: `ModuleAuthBindingFactory`, `JibitAuthenticationProvider`, `TokenRefreshHandler` (Task 5, 6, 7); `JibitApiClient` (Task 3).
- Produces: `JibitClient(JibitClientOptions options) : IDisposable`; `JibitClient(JibitClientOptions options, HttpMessageHandler primaryHandler) : IDisposable` with public `Alpha`, `Cobank`, `Directdebit`, `Ide`, `Mzahub`, `Ppg`, `Pulse` properties; the `JibitApiException` global alias. Task 9 and 10 depend on both constructors.

- [ ] **Step 1: Write the failing tests**

Create `JibitSharp.Tests/JibitClientTests.cs`:

```csharp
using JibitSharp.Tests.TestSupport;

namespace JibitSharp.Tests;

public class JibitClientTests
{
    private static JibitClient CreateClient(JibitClientOptions? options = null)
    {
        var handler = new FakeHttpMessageHandler(_ => Task.FromResult(new HttpResponseMessage(System.Net.HttpStatusCode.OK)));
        return new JibitClient(options ?? new JibitClientOptions(), handler);
    }

    [Fact]
    public void ExposesAllSevenModuleNavigationProperties()
    {
        using var client = CreateClient();

        Assert.NotNull(client.Alpha);
        Assert.NotNull(client.Cobank);
        Assert.NotNull(client.Directdebit);
        Assert.NotNull(client.Ide);
        Assert.NotNull(client.Mzahub);
        Assert.NotNull(client.Ppg);
        Assert.NotNull(client.Pulse);
    }

    [Fact]
    public void ThrowsWhenOptionsIsNull()
    {
        var handler = new FakeHttpMessageHandler(_ => Task.FromResult(new HttpResponseMessage()));
        Assert.Throws<ArgumentNullException>(() => new JibitClient(null!, handler));
    }

    [Fact]
    public void ThrowsWhenPrimaryHandlerIsNull()
    {
        Assert.Throws<ArgumentNullException>(() => new JibitClient(new JibitClientOptions(), (HttpMessageHandler)null!));
    }
}
```

- [ ] **Step 2: Run to verify it fails**

Run: `dotnet test JibitSharp.Tests/JibitSharp.Tests.csproj --filter FullyQualifiedName~JibitClientTests`
Expected: FAIL — compile error, `JibitClient` does not exist.

- [ ] **Step 3: Implement**

Create `JibitSharp/GlobalUsings.cs`:

```csharp
global using JibitApiException = JibitSharp.Generated.Models.Error;
```

Create `JibitSharp/JibitClient.cs`:

```csharp
using JibitSharp.Auth;
using JibitSharp.Generated;
using JibitSharp.Generated.Alpha;
using JibitSharp.Generated.Cobank;
using JibitSharp.Generated.Directdebit;
using JibitSharp.Generated.Ide;
using JibitSharp.Generated.Mzahub;
using JibitSharp.Generated.Ppg;
using JibitSharp.Generated.Pulse;
using Microsoft.Kiota.Http.HttpClientLibrary;

namespace JibitSharp;

public sealed class JibitClient : IDisposable
{
    private readonly HttpClient _httpClient;
    private readonly JibitApiClient _generated;

    public JibitClient(JibitClientOptions options)
        : this(options, new SocketsHttpHandler())
    {
    }

    public JibitClient(JibitClientOptions options, HttpMessageHandler primaryHandler)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(primaryHandler);

        JibitApiClient? generated = null;
        var bindings = ModuleAuthBindingFactory.Create(options, () => generated!);

        var refreshHandler = new TokenRefreshHandler(bindings) { InnerHandler = primaryHandler };
        _httpClient = new HttpClient(refreshHandler);

        var authProvider = new JibitAuthenticationProvider(bindings);
        var adapter = new HttpClientRequestAdapter(authProvider, httpClient: _httpClient)
        {
            BaseUrl = options.BaseUrl,
        };

        generated = new JibitApiClient(adapter);
        _generated = generated;
    }

    public AlphaRequestBuilder Alpha => _generated.Alpha;
    public CobankRequestBuilder Cobank => _generated.Cobank;
    public DirectdebitRequestBuilder Directdebit => _generated.Directdebit;
    public IdeRequestBuilder Ide => _generated.Ide;
    public MzahubRequestBuilder Mzahub => _generated.Mzahub;
    public PpgRequestBuilder Ppg => _generated.Ppg;
    public PulseRequestBuilder Pulse => _generated.Pulse;

    public void Dispose() => _httpClient.Dispose();
}
```

- [ ] **Step 4: Run to verify it passes**

Run: `dotnet test JibitSharp.Tests/JibitSharp.Tests.csproj --filter FullyQualifiedName~JibitClientTests`
Expected: `Passed! - Failed: 0, Passed: 3, Skipped: 0, Total: 3`

- [ ] **Step 5: Commit**

```bash
git add JibitSharp/GlobalUsings.cs JibitSharp/JibitClient.cs JibitSharp.Tests/JibitClientTests.cs
git commit -m "Add JibitClient composition root and JibitApiException alias"
```

---

### Task 9: Dependency injection extension with standard resilience

**Files:**
- Modify: `JibitSharp/JibitSharp.csproj` (add `Microsoft.Extensions.Http.Resilience`, `Microsoft.Extensions.DependencyInjection.Abstractions`)
- Modify: `JibitSharp.Tests/JibitSharp.Tests.csproj` (add `Microsoft.Extensions.DependencyInjection`, concrete)
- Create: `JibitSharp/DependencyInjection/ServiceCollectionExtensions.cs`
- Test: `JibitSharp.Tests/DependencyInjection/ServiceCollectionExtensionsTests.cs`

**Interfaces:**
- Consumes: `JibitClient` (Task 8).
- Produces: `JibitSharp.DependencyInjection.ServiceCollectionExtensions.AddJibitSharp(this IServiceCollection, Action<JibitClientOptions>) -> IHttpClientBuilder`, registering a singleton `JibitClient`.

- [ ] **Step 1: Add packages**

In `JibitSharp/JibitSharp.csproj`, extend the existing `<ItemGroup>` with the `PackageReference`s:

```xml
    <ItemGroup>
        <PackageReference Include="Microsoft.Kiota.Bundle" Version="2.0.0" />
        <PackageReference Include="Microsoft.Extensions.Http.Resilience" Version="10.9.0" />
        <PackageReference Include="Microsoft.Extensions.DependencyInjection.Abstractions" Version="10.0.11" />
    </ItemGroup>
```

In `JibitSharp.Tests/JibitSharp.Tests.csproj`, add to the existing `PackageReference` `<ItemGroup>`:

```xml
        <PackageReference Include="Microsoft.Extensions.DependencyInjection" Version="10.0.11" />
```

- [ ] **Step 2: Write the failing tests**

Create `JibitSharp.Tests/DependencyInjection/ServiceCollectionExtensionsTests.cs`:

```csharp
using JibitSharp.Auth;
using JibitSharp.DependencyInjection;
using Microsoft.Extensions.DependencyInjection;

namespace JibitSharp.Tests.DependencyInjection;

public class ServiceCollectionExtensionsTests
{
    [Fact]
    public void AddJibitSharp_ResolvesAWorkingJibitClient()
    {
        var services = new ServiceCollection();
        services.AddJibitSharp(options =>
        {
            options.Cobank = new JibitCredentials("key", "secret");
        });

        using var provider = services.BuildServiceProvider();
        var client = provider.GetRequiredService<JibitClient>();

        Assert.NotNull(client.Alpha);
        Assert.NotNull(client.Cobank);
    }

    [Fact]
    public void AddJibitSharp_ReturnsSameSingletonOnRepeatedResolution()
    {
        var services = new ServiceCollection();
        services.AddJibitSharp(_ => { });

        using var provider = services.BuildServiceProvider();
        var first = provider.GetRequiredService<JibitClient>();
        var second = provider.GetRequiredService<JibitClient>();

        Assert.Same(first, second);
    }

    [Fact]
    public void AddJibitSharp_ThrowsWhenConfigureOptionsIsNull()
    {
        var services = new ServiceCollection();
        Assert.Throws<ArgumentNullException>(() => services.AddJibitSharp(null!));
    }
}
```

- [ ] **Step 3: Run to verify it fails**

Run: `dotnet test JibitSharp.Tests/JibitSharp.Tests.csproj --filter FullyQualifiedName~ServiceCollectionExtensionsTests`
Expected: FAIL — compile error, `AddJibitSharp` does not exist.

- [ ] **Step 4: Implement**

Create `JibitSharp/DependencyInjection/ServiceCollectionExtensions.cs`:

```csharp
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Http;

namespace JibitSharp.DependencyInjection;

public static class ServiceCollectionExtensions
{
    private const string PrimaryHttpClientName = "JibitSharp.Primary";

    public static IHttpClientBuilder AddJibitSharp(this IServiceCollection services, Action<JibitClientOptions> configureOptions)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configureOptions);

        var options = new JibitClientOptions();
        configureOptions(options);

        var builder = services.AddHttpClient(PrimaryHttpClientName);
        builder.AddStandardResilienceHandler();

        services.AddSingleton(sp =>
        {
            var handlerFactory = sp.GetRequiredService<IHttpMessageHandlerFactory>();
            var primaryHandler = handlerFactory.CreateHandler(PrimaryHttpClientName);
            return new JibitClient(options, primaryHandler);
        });

        return builder;
    }
}
```

- [ ] **Step 5: Run to verify it passes**

Run: `dotnet test JibitSharp.Tests/JibitSharp.Tests.csproj --filter FullyQualifiedName~ServiceCollectionExtensionsTests`
Expected: `Passed! - Failed: 0, Passed: 3, Skipped: 0, Total: 3`

- [ ] **Step 6: Run the full test suite**

Run: `dotnet test`
Expected: all tests across the solution pass (0 failures).

- [ ] **Step 7: Commit**

```bash
git add JibitSharp/JibitSharp.csproj JibitSharp.Tests/JibitSharp.Tests.csproj JibitSharp/DependencyInjection JibitSharp.Tests/DependencyInjection
git commit -m "Add AddJibitSharp DI extension with standard resilience handler"
```

---

### Task 10: Cross-module smoke tests and `JibitApiException` verification

**Files:**
- Test: `JibitSharp.Tests/ModuleSmokeTests.cs`

**Interfaces:**
- Consumes: `JibitClient` (Task 8), `FakeHttpMessageHandler` (Task 6), `JibitApiException` alias (Task 8), and one real generated operation per credentialed module (Task 3).
- Produces: nothing new — this task is pure verification that the full stack (auth injection, typed responses, error unification) works end-to-end for every credentialed module.

- [ ] **Step 1: Write the smoke tests**

Create `JibitSharp.Tests/ModuleSmokeTests.cs`:

```csharp
using System.Net;
using System.Text;
using JibitSharp.Auth;
using JibitSharp.Generated.Models;
using JibitSharp.Tests.TestSupport;

namespace JibitSharp.Tests;

public class ModuleSmokeTests
{
    private static HttpResponseMessage JsonResponse(string json, HttpStatusCode statusCode = HttpStatusCode.OK)
        => new(statusCode) { Content = new StringContent(json, Encoding.UTF8, "application/json") };

    [Fact]
    public async Task Cobank_InjectsBearerTokenAndReturnsTypedResponse()
    {
        var handler = new FakeHttpMessageHandler(request =>
        {
            if (request.RequestUri!.AbsolutePath == "/cobank/v1/tokens/generate")
            {
                return Task.FromResult(JsonResponse("""{"accessToken":"cobank-token","refreshToken":"cobank-refresh"}"""));
            }

            Assert.Equal("Bearer cobank-token", request.Headers.Authorization?.ToString());
            return Task.FromResult(JsonResponse("""{"trackId":"track-1"}"""));
        });

        var options = new JibitClientOptions { Cobank = new JibitCredentials("key", "secret") };
        using var client = new JibitClient(options, handler);

        var result = await client.Cobank.V1.Orders.Settlement.PostAsync(new SettlementRequestDTO());

        Assert.NotNull(result);
    }

    [Fact]
    public async Task Ppg_InjectsBearerTokenAndReturnsTypedResponse()
    {
        var handler = new FakeHttpMessageHandler(request =>
        {
            if (request.RequestUri!.AbsolutePath == "/ppg/v3/tokens")
            {
                return Task.FromResult(JsonResponse("""{"accessToken":"ppg-token","refreshToken":"ppg-refresh"}"""));
            }

            Assert.Equal("Bearer ppg-token", request.Headers.Authorization?.ToString());
            return Task.FromResult(JsonResponse("""{"purchaseId":"p1"}"""));
        });

        var options = new JibitClientOptions { Ppg = new JibitCredentials("key", "secret") };
        using var client = new JibitClient(options, handler);

        var result = await client.Ppg.V3.Purchases.PostAsync(new CreatePurchaseRequest());

        Assert.NotNull(result);
    }

    [Fact]
    public async Task Ide_InjectsBearerTokenAndReturnsTypedResponse()
    {
        var handler = new FakeHttpMessageHandler(request =>
        {
            if (request.RequestUri!.AbsolutePath == "/ide/v1/tokens/generate")
            {
                return Task.FromResult(JsonResponse("""{"accessToken":"ide-token","refreshToken":"ide-refresh"}"""));
            }

            Assert.Equal("Bearer ide-token", request.Headers.Authorization?.ToString());
            return Task.FromResult(JsonResponse("""{"state":"CLEAN"}"""));
        });

        var options = new JibitClientOptions { Ide = new JibitCredentials("key", "secret") };
        using var client = new JibitClient(options, handler);

        var result = await client.Ide.V1.Services.Social.Credit.Inquiry.GetAsync();

        Assert.NotNull(result);
    }

    [Fact]
    public async Task Directdebit_InjectsBearerTokenAndReturnsTypedResponse()
    {
        var handler = new FakeHttpMessageHandler(request =>
        {
            if (request.RequestUri!.AbsolutePath == "/directdebit/api/v1/auth/authenticate")
            {
                return Task.FromResult(JsonResponse("""{"access_token":"dd-token","refresh_token":"dd-refresh"}"""));
            }

            Assert.Equal("Bearer dd-token", request.Headers.Authorization?.ToString());
            return Task.FromResult(JsonResponse("""{"transactionNo":"tx-1"}"""));
        });

        var options = new JibitClientOptions { Directdebit = new JibitCredentials("key", "secret") };
        using var client = new JibitClient(options, handler);

        var result = await client.Directdebit.Api.V1.Transaction.Collect.PostAsync(new TxCollectionDto());

        Assert.NotNull(result);
    }

    [Fact]
    public async Task Pulse_InjectsBearerTokenAndReturnsTypedResponse()
    {
        var handler = new FakeHttpMessageHandler(request =>
        {
            if (request.RequestUri!.AbsolutePath == "/pulse/api/v1/auth/authenticate")
            {
                return Task.FromResult(JsonResponse("""{"access_token":"pulse-token","refresh_token":"pulse-refresh"}"""));
            }

            Assert.Equal("Bearer pulse-token", request.Headers.Authorization?.ToString());
            return Task.FromResult(JsonResponse("""{"messageId":"m1"}"""));
        });

        var options = new JibitClientOptions { Pulse = new JibitCredentials("key", "secret") };
        using var client = new JibitClient(options, handler);

        var result = await client.Pulse.Api.V1.Message.Sms.Send.PostAsync(new SimpleSmsOrderRequest());

        Assert.NotNull(result);
    }

    [Fact]
    public async Task Mzahub_InjectsBearerTokenAndReturnsTypedResponse()
    {
        var handler = new FakeHttpMessageHandler(request =>
        {
            if (request.RequestUri!.AbsolutePath == "/mzahub/v1/auth/login")
            {
                return Task.FromResult(JsonResponse("""{"accessToken":"mzahub-token","refreshToken":"mzahub-refresh"}"""));
            }

            Assert.Equal("Bearer mzahub-token", request.Headers.Authorization?.ToString());
            return Task.FromResult(JsonResponse("""{"trackId":"track-1"}"""));
        });

        var options = new JibitClientOptions { Mzahub = new JibitCredentials("key", "secret") };
        using var client = new JibitClient(options, handler);

        var result = await client.Mzahub.V1.Contracts.Cancel.PostAsync(config =>
            config.QueryParameters.TrackId = "track-1");

        Assert.NotNull(result);
    }

    [Fact]
    public async Task NonSuccessResponse_ThrowsJibitApiExceptionWithCodeAndMessage()
    {
        var handler = new FakeHttpMessageHandler(request =>
        {
            if (request.RequestUri!.AbsolutePath == "/cobank/v1/tokens/generate")
            {
                return Task.FromResult(JsonResponse("""{"accessToken":"cobank-token","refreshToken":"cobank-refresh"}"""));
            }

            return Task.FromResult(JsonResponse("""{"code":"handler.not_found","message":"not found"}""", HttpStatusCode.NotFound));
        });

        var options = new JibitClientOptions { Cobank = new JibitCredentials("key", "secret") };
        using var client = new JibitClient(options, handler);

        var exception = await Assert.ThrowsAsync<JibitApiException>(
            () => client.Cobank.V1.Orders.Settlement.PostAsync(new SettlementRequestDTO()));

        Assert.Equal("handler.not_found", exception.Code);
        Assert.Equal("not found", exception.Message);
        Assert.Equal(404, exception.ResponseStatusCode);
    }

    [Fact]
    public async Task DifferentModule_ThrowsTheSameJibitApiExceptionType()
    {
        var handler = new FakeHttpMessageHandler(request =>
        {
            if (request.RequestUri!.AbsolutePath == "/ppg/v3/tokens")
            {
                return Task.FromResult(JsonResponse("""{"accessToken":"ppg-token","refreshToken":"ppg-refresh"}"""));
            }

            return Task.FromResult(JsonResponse("""{"code":"ppg.invalid","message":"invalid request"}""", HttpStatusCode.BadRequest));
        });

        var options = new JibitClientOptions { Ppg = new JibitCredentials("key", "secret") };
        using var client = new JibitClient(options, handler);

        var exception = await Assert.ThrowsAsync<JibitApiException>(
            () => client.Ppg.V3.Purchases.PostAsync(new CreatePurchaseRequest()));

        Assert.Equal("ppg.invalid", exception.Code);
    }

    [Fact]
    public async Task Alpha_NeverReceivesAnAuthorizationHeader()
    {
        var handler = new FakeHttpMessageHandler(request =>
        {
            Assert.False(request.Headers.Contains("Authorization"));
            return Task.FromResult(JsonResponse("\"ok\""));
        });

        using var client = new JibitClient(new JibitClientOptions(), handler);
        var body = new Microsoft.Kiota.Abstractions.MultipartBody();
        body.AddOrReplacePart("file", "application/octet-stream", new MemoryStream(new byte[] { 1, 2, 3 }), "card.jpg");

        await client.Alpha.Bank.Card.PostAsync(body);
    }
}
```

- [ ] **Step 2: Run to verify current state**

Run: `dotnet test JibitSharp.Tests/JibitSharp.Tests.csproj --filter FullyQualifiedName~ModuleSmokeTests`
Expected: all 9 tests already compile against the code from Tasks 1–9 (no new production code needed) and PASS. If any fail, the failure identifies exactly which module's binding, generated navigation path, or error mapping is wrong — fix that specific `ModuleAuthBindingFactory`/`JibitClient` code (not this test file) before proceeding.

- [ ] **Step 3: Run the full suite**

Run: `dotnet test`
Expected: `Failed: 0` across the entire solution.

- [ ] **Step 4: Commit**

```bash
git add JibitSharp.Tests/ModuleSmokeTests.cs
git commit -m "Add cross-module smoke tests proving auth injection and error unification"
```

---

### Task 11: Packaging metadata and README

**Files:**
- Modify: `JibitSharp/JibitSharp.csproj` (NuGet package metadata)
- Create: `JibitSharp/README.md`
- Create: `LICENSE`

**Interfaces:**
- Produces: a `dotnet pack`-able `JibitSharp` NuGet package. No code interfaces — this task only adds metadata/docs.

- [ ] **Step 1: Add package metadata**

In `JibitSharp/JibitSharp.csproj`, add a new `<PropertyGroup>` after the existing one:

```xml
    <PropertyGroup>
        <PackageId>JibitSharp</PackageId>
        <Version>0.1.0</Version>
        <Authors>Mohamadreza Naakhleh</Authors>
        <Description>Unofficial C# SDK for Jibit's APIs: Cobank (accounts), payment gateway, biometric authentication, SMS, inquiry, digital contract/signature, and direct debit.</Description>
        <PackageLicenseExpression>MIT</PackageLicenseExpression>
        <PackageReadmeFile>README.md</PackageReadmeFile>
        <GenerateDocumentationFile>true</GenerateDocumentationFile>
        <NoWarn>$(NoWarn);CS1591</NoWarn>
    </PropertyGroup>

    <ItemGroup>
        <None Include="README.md" Pack="true" PackagePath="" />
    </ItemGroup>
```

- [ ] **Step 2: Write the package README**

Create `JibitSharp/README.md`:

```markdown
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
  `X-REAL-IP` header per the spec, but Kiota does not generate a way to
  set it — those specific operations cannot be called through this SDK
  until that's addressed upstream or worked around in a future release.

## Regenerating the client

After `openapi/document.json` changes:

```
./scripts/generate.sh
```

Requires the `Microsoft.OpenApi.Kiota` global tool (installed
automatically by the script if missing, pinned to `1.34.1`).
```

- [ ] **Step 3: Add a LICENSE file**

Create `LICENSE` (MIT, current year, matching `Authors` above):

```
MIT License

Copyright (c) 2026 Mohamadreza Naakhleh

Permission is hereby granted, free of charge, to any person obtaining a copy
of this software and associated documentation files (the "Software"), to deal
in the Software without restriction, including without limitation the rights
to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
copies of the Software, and to permit persons to whom the Software is
furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all
copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
SOFTWARE.
```

- [ ] **Step 4: Verify the package builds**

Run: `dotnet pack JibitSharp/JibitSharp.csproj -c Release -o /tmp/jibitsharp-pack`
Expected: `Successfully created package '/tmp/jibitsharp-pack/JibitSharp.0.1.0.nupkg'.`

- [ ] **Step 5: Run the full solution test suite one last time**

Run: `dotnet test`
Expected: `Failed: 0` across the entire solution (all tasks' tests combined).

- [ ] **Step 6: Commit**

```bash
git add JibitSharp/JibitSharp.csproj JibitSharp/README.md LICENSE
git commit -m "Add NuGet package metadata, README, and LICENSE"
```

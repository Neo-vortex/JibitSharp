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

        var opsWithNoErrorResponse = 0;
        foreach (var pathProperty in normalized["paths"]!.AsObject())
        {
            foreach (var method in new[] { "get", "post", "put", "delete", "patch" })
            {
                if (pathProperty.Value![method] is not JsonObject operation) continue;
                var responses = operation["responses"]!.AsObject();
                var hasErrorResponse = responses.Any(kvp => kvp.Key == "default" || (int.TryParse(kvp.Key, out var code) && code >= 300));
                if (!hasErrorResponse) opsWithNoErrorResponse++;
            }
        }
        Assert.Equal(0, opsWithNoErrorResponse);
    }

    [Fact]
    public void AddsDefaultErrorResponseWhenOperationHasNoNonSuccessResponse()
    {
        var document = JsonNode.Parse("""
        {
          "paths": {
            "/x": {
              "post": {
                "responses": {
                  "200": { "description": "OK" }
                }
              }
            }
          }
        }
        """)!;

        var normalized = SpecPatcher.Normalize(document);

        Assert.Equal(
            "#/components/responses/ErrorResponse",
            normalized["paths"]!["/x"]!["post"]!["responses"]!["default"]!["$ref"]!.GetValue<string>());
    }

    [Fact]
    public void AddsDefaultErrorResponseWhenOperationsOnlyResponseIs204NoContent()
    {
        var document = JsonNode.Parse("""
        {
          "paths": {
            "/x": {
              "post": {
                "responses": {
                  "204": { "description": "No Content" }
                }
              }
            }
          }
        }
        """)!;

        var normalized = SpecPatcher.Normalize(document);

        Assert.Equal(
            "#/components/responses/ErrorResponse",
            normalized["paths"]!["/x"]!["post"]!["responses"]!["default"]!["$ref"]!.GetValue<string>());
    }

    [Fact]
    public void DoesNotAddDefaultErrorResponseWhenOneAlreadyExists()
    {
        var document = JsonNode.Parse("""
        {
          "paths": {
            "/x": {
              "post": {
                "responses": {
                  "200": { "description": "OK" },
                  "404": {
                    "description": "Not found",
                    "content": {
                      "application/json": { "schema": { "$ref": "#/components/schemas/ErrorResponseDTO" } }
                    }
                  }
                }
              }
            }
          }
        }
        """)!;

        var normalized = SpecPatcher.Normalize(document);

        Assert.False(normalized["paths"]!["/x"]!["post"]!["responses"]!.AsObject().ContainsKey("default"));
    }

    [Fact]
    public void AddsDefaultErrorResponseWhenExistingNonSuccessResponseHasNoRefOrContent()
    {
        // Mirrors the real spec's GET /ide/v1/static/doc, whose only non-2xx response is a bare
        // "default": { "description": "Server error" } with no $ref and no content — Kiota can't
        // turn that into an errorMapping entry, so it must be treated as NOT already handled and
        // upgraded to a real error response.
        var document = JsonNode.Parse("""
        {
          "paths": {
            "/x": {
              "get": {
                "responses": {
                  "200": { "description": "OK" },
                  "default": { "description": "Server error" }
                }
              }
            }
          }
        }
        """)!;

        var normalized = SpecPatcher.Normalize(document);

        Assert.Equal(
            "#/components/responses/ErrorResponse",
            normalized["paths"]!["/x"]!["get"]!["responses"]!["default"]!["$ref"]!.GetValue<string>());
    }
}

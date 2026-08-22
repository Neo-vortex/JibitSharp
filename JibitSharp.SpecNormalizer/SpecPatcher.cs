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
        AddDefaultErrorResponses(root);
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

    private static void AddDefaultErrorResponses(JsonObject root)
    {
        if (root["paths"] is not JsonObject paths) return;
        foreach (var pathProperty in paths)
        {
            if (pathProperty.Value is not JsonObject pathItem) continue;
            foreach (var method in HttpMethods)
            {
                if (pathItem[method] is not JsonObject operation) continue;
                if (operation["responses"] is not JsonObject responses) continue;

                // A non-2xx response only "counts" as a real error response if it actually
                // describes something Kiota can turn into an error type (a $ref or an inline
                // content schema) — a bare { "description": "..." } with neither produces no
                // errorMapping entry, so it must not be treated as already-handled.
                var hasNonSuccessResponse = responses.Any(kvp =>
                    !kvp.Key.StartsWith("2", StringComparison.Ordinal) &&
                    kvp.Value is JsonObject responseObj &&
                    (responseObj.ContainsKey("$ref") || responseObj.ContainsKey("content")));
                if (!hasNonSuccessResponse)
                {
                    responses["default"] = new JsonObject { ["$ref"] = "#/components/responses/ErrorResponse" };
                }
            }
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

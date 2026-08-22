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

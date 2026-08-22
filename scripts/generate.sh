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

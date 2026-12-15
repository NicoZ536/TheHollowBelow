#!/usr/bin/env bash
# Builds and runs the gameplay-ai domain tests on plain .NET 8 (no Unity needed).
# Usage: ./run-tests.sh [dotnet test args], e.g. ./run-tests.sh --filter "FullyQualifiedName~Door"
set -euo pipefail
cd "$(dirname "$0")"
dotnet test GameplayAI.Tests.csproj --nologo -p:UseSharedCompilation=false "$@"

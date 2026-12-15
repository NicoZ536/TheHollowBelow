#!/usr/bin/env bash
# Builds and runs the gameplay-ai domain tests on plain .NET 8 (no Unity needed).
# Usage: ./run-tests.sh [NUnitLite args], e.g. ./run-tests.sh --where "class =~ Door"
set -euo pipefail
cd "$(dirname "$0")"
dotnet build GameplayAI.Tests.csproj -nologo -v q -p:UseSharedCompilation=false
dotnet bin/Debug/net8.0/GameplayAI.Tests.dll --noresult "$@"

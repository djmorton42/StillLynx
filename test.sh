#!/bin/bash
# Run all tests.
set -e
cd "$(dirname "$0")"
dotnet test

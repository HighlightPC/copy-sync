#!/usr/bin/env bash
# Baut und startet die automatischen Tests (tests/). Unter Linux/macOS mit Mono, unter Windows (Git Bash) direkt.
# Optional: ein Filter auf den Testnamen, z. B.  tools/run_tests.sh Fortschritt
set -euo pipefail
cd "$(dirname "$0")/.."

dotnet build tests -c Release -nologo -v quiet
EXE=tests/bin/Release/net48/HPC-CopySync.Tests.exe
case "$(uname -s)" in
  MINGW*|MSYS*|CYGWIN*) "$EXE" "$@" ;;
  *) command -v mono >/dev/null || { echo "Mono fehlt (z. B. apt install mono-runtime libmono-system-windows-forms4.0-cil libmono-system-runtime-serialization4.0-cil libmono-system-management4.0-cil libmono-system-xml-linq4.0-cil)" >&2; exit 1; }
     mono "$EXE" "$@" ;;
esac

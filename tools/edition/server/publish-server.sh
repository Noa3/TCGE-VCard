#!/usr/bin/env bash
# Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
# No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

# Publishes the dedicated server as one self-contained folder per platform.
#
#   tools/edition/server/publish-server.sh <output dir> [rid ...]
#
# Default platforms: linux-x64 linux-arm64 win-x64 osx-arm64 osx-x64. Each lands in
# <output dir>/<rid>/ (start it with ./tcgengine-server, or tcgengine-server.exe on Windows) and the
# folder size is printed. The output directory must lie outside the source tree, so a publish never
# ends up in a commit. Run from an edition tree (its Directory.Edition.props names the edition) or from
# the full repository with TCGE_EDITION=<edition>.
set -euo pipefail
here="$(cd "$(dirname "${BASH_SOURCE[0]}")/../../.." && pwd)"
out="${1:?usage: publish-server.sh <output dir> [rid ...]}"
shift || true
mkdir -p "$out"
out="$(cd "$out" && pwd)"
case "$out/" in "$here"/*) echo "publish-server.sh: output must be outside $here" >&2; exit 2;; esac
edition="${TCGE_EDITION:-$(sed -n 's:.*<TcgeEdition>\(.*\)</TcgeEdition>.*:\1:p' "$here/Directory.Edition.props" 2>/dev/null)}"
[ -n "$edition" ] || { echo "publish-server.sh: no edition (Directory.Edition.props or TCGE_EDITION)" >&2; exit 2; }
rids=("$@")
[ ${#rids[@]} -gt 0 ] || rids=(linux-x64 linux-arm64 win-x64 osx-arm64 osx-x64)
for rid in "${rids[@]}"; do
  dotnet publish "$here/src/TCGEngine.Server/TCGEngine.Server.csproj" -c Release -r "$rid" \
    --self-contained true -p:TcgeEdition="$edition" -p:PublishSingleFile=false \
    -p:DebugType=none -p:GenerateDocumentationFile=false -m:"${TCGE_THREADS:-6}" -nodeReuse:false \
    -o "$out/$rid" -v:q
  printf '%s\t%s\t%s files\n' "$rid" "$(du -sh "$out/$rid" | cut -f1)" "$(find "$out/$rid" -type f | wc -l)"
done

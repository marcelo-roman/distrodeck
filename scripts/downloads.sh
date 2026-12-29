#!/bin/bash
# Prints how many times each file of each release was downloaded. GitHub counts it, without anything about who downloaded.
# The app downloads the installer to update itself, so updates count too.
set -euo pipefail
cd "$(dirname "$0")/.."
repo=${1:-$(gh repo view --json nameWithOwner -q .nameWithOwner)}
gh api --paginate "repos/$repo/releases" -q '.[] | .tag_name as $tag | .assets[] | select(.name != "SHA256SUMS.txt") | [$tag, .download_count, .name] | @tsv' |
  awk -F '\t' '{ printf "%-16s %7d  %s\n", $1, $2, $3; total += $2 } END { printf "%-16s %7d\n", "total", total }'

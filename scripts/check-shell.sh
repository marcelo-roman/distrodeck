#!/bin/bash
# Checks the scripts of the repository and the ones the app sends to the distributions, which receive their variables from the code.
set -euo pipefail
cd "$(dirname "$0")/.."
shellcheck --severity=warning scripts/*.sh
# SC1090: the shell configuration of the user. SC2034 and SC2154: variables set or used by the other half of the script. SC2088: "~" is expanded by the app.
shellcheck --shell=sh --severity=warning --exclude=SC1090,SC2034,SC2154,SC2088 src/Distrodeck.Infrastructure/Wsl/Scripts/*.sh

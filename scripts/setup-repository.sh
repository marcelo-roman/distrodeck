#!/bin/bash
# Applies the settings and the rules of the repository on GitHub. Run it again after changing them, and after making the repository public.
set -uo pipefail
cd "$(dirname "$0")/.." || exit 1
repo=${1:-$(gh repo view --json nameWithOwner -q .nameWithOwner)}

try() { # description | command...
  local description=$1; shift
  if output=$("$@" 2>&1); then echo "ok       $description"; else echo "skipped  $description: $(tail -n 1 <<< "$output" | cut -c1-140)"; fi
}

apply_ruleset() { # file
  local name id
  name=$(jq -r .name "$1")
  id=$(gh api "repos/$repo/rulesets" -q ".[] | select(.name == \"$name\") | .id") || { echo "$id"; return 1; }
  if [ -n "$id" ]; then gh api -X PUT "repos/$repo/rulesets/$id" --input "$1"; else gh api -X POST "repos/$repo/rulesets" --input "$1"; fi
}

limit_environment_to_tags() { # environment
  gh api -X PUT "repos/$repo/environments/$1" -F "deployment_branch_policy[protected_branches]=false" -F "deployment_branch_policy[custom_branch_policies]=true" || return 1
  [ -n "$(gh api "repos/$repo/environments/$1/deployment-branch-policies" -q '.branch_policies[] | select(.name == "v*" and .type == "tag") | .id')" ] ||
    gh api -X POST "repos/$repo/environments/$1/deployment-branch-policies" -f name='v*' -f type=tag
}

try "squash only, branches deleted after merging" gh api -X PATCH "repos/$repo" \
  -F allow_squash_merge=true -F allow_merge_commit=false -F allow_rebase_merge=false -F delete_branch_on_merge=true -F allow_update_branch=true \
  -f squash_merge_commit_title=PR_TITLE -f squash_merge_commit_message=PR_BODY -F has_wiki=false -F has_projects=false
try "topics" gh repo edit "$repo" --add-topic wsl,wsl2,windows,windows-11,linux,docker,backup,wpf,dotnet,developer-tools
try "read-only token in pipelines" gh api -X PUT "repos/$repo/actions/permissions/workflow" -f default_workflow_permissions=read -F can_approve_pull_request_reviews=false
try "alerts of vulnerable dependencies" gh api -X PUT "repos/$repo/vulnerability-alerts"
try "fixes of vulnerable dependencies" gh api -X PUT "repos/$repo/automated-security-fixes"
try "private vulnerability reports (public only)" gh api -X PUT "repos/$repo/private-vulnerability-reporting"
try "approval for first contributions (public only)" gh api -X PUT "repos/$repo/actions/permissions/fork-pr-contributor-approval" -f approval_policy=first_time_contributors
try "environment of the Microsoft Store, only for tags" limit_environment_to_tags microsoft-store
for file in .github/rulesets/*.json; do try "ruleset $(basename "$file" .json)" apply_ruleset "$file"; done

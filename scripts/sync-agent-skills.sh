#!/usr/bin/env bash
#
# Sync vendored upstream agent skills into .agents/skills/.
#
# Two upstream sources are vendored:
#   - dotnet/skills      (https://github.com/dotnet/skills)       -> .NET skills
#   - MicrosoftDocs/mcp  (https://github.com/MicrosoftDocs/mcp)   -> Microsoft Docs skills
#
# Both publish skills in the Anthropic/Claude plugin layout
# (plugins/<plugin>/skills/<skill>/SKILL.md). OpenCode cannot consume that
# plugin manifest format, but every skill is a plain SKILL.md, so the content
# is copied into .agents/skills/ where both Cursor and OpenCode discover it.
#
# The curated subset below is deliberately narrower than upstream: it covers
# this repository's stack (.NET 10, Blazor, EF Core, xUnit v3 with
# Microsoft.Testing.Platform) and skips MAUI, WinForms, .NET 11, AOT/PInvoke,
# template-engine, and MSTest/NUnit migration skills.
#
# Usage:
#   scripts/sync-agent-skills.sh            # sync to the recorded upstream ref
#   scripts/sync-agent-skills.sh --update   # move to the latest upstream main
#
set -euo pipefail

root="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
cd "$root"

skills_dir=".agents/skills"

usage() {
  cat <<'EOF'
Usage: scripts/sync-agent-skills.sh [--update]

Syncs the curated subset of upstream agent skills into .agents/skills/.

  (no flag)   Sync to the upstream refs recorded in .agents/skills/.upstream-*-ref
  --update    Move to the latest upstream main, then sync
  -h, --help  Show this help
EOF
}

case "${1:-}" in
  -h|--help)
    usage
    exit 0
    ;;
esac

work_dir="$(mktemp -d "${TMPDIR:-/tmp}/potsure-skills.XXXXXX")"
trap 'rm -rf "$work_dir"' EXIT

dotnet_repo="https://github.com/dotnet/skills.git"
dotnet_ref="$(cat "$root/.agents/skills/.upstream-dotnet-ref" 2>/dev/null || echo main)"

docs_repo="https://github.com/MicrosoftDocs/mcp.git"
docs_ref="$(cat "$root/.agents/skills/.upstream-docs-ref" 2>/dev/null || echo main)"

# Curated .NET skills: "<plugin>/<skill>" entries.
dotnet_skills=(
  # dotnet
  "dotnet/csharp-expert"
  "dotnet/csharp-refactoring"
  "dotnet/dotnet-breaking-changes"
  "dotnet/msbuild"
  "dotnet/setup-local-sdk"
  # dotnet-blazor
  "dotnet-blazor/add-aspire-to-blazor"
  "dotnet-blazor/author-component"
  "dotnet-blazor/collect-user-input"
  "dotnet-blazor/configure-auth"
  "dotnet-blazor/coordinate-components"
  "dotnet-blazor/create-blazor-project"
  "dotnet-blazor/fetch-and-send-data"
  "dotnet-blazor/plan-ui-change"
  "dotnet-blazor/support-prerendering"
  "dotnet-blazor/syncfusion-blazor-toolkit-install"
  "dotnet-blazor/use-igniteui-blazor"
  "dotnet-blazor/use-js-interop"
  # dotnet-data
  "dotnet-data/create-datadriven-aspnetcore"
  "dotnet-data/optimizing-ef-core-queries"
  # dotnet-test
  "dotnet-test/dotnet-test-runner"
  "dotnet-test/dotnet-testability"
  "dotnet-test/test-authoring"
  "dotnet-test/test-evidence"
  "dotnet-test/test-review"
  # dotnet-nuget
  "dotnet-nuget/convert-to-cpm"
  # dotnet-aspnetcore
  "dotnet-aspnetcore/convert-blazor-server-to-webapp"
  "dotnet-aspnetcore/dotnet-webapi"
  # dotnet-msbuild
  "dotnet-msbuild/binlog-failure-analysis"
  "dotnet-msbuild/troubleshoot-binlog-mcp"
  "dotnet-msbuild/msbuild-antipatterns"
  "dotnet-msbuild/resolve-project-references"
  "dotnet-msbuild/property-patterns"
  "dotnet-msbuild/item-management"
  "dotnet-msbuild/target-authoring"
  # dotnet-diag
  "dotnet-diag/analyzing-dotnet-performance"
  "dotnet-diag/dotnet-trace-collect"
  # dotnet-upgrade
  "dotnet-upgrade/migrate-nullable-references"
)

# Curated Microsoft Docs skills.
docs_skills=(
  "microsoft-docs"
  "microsoft-code-reference"
  "microsoft-skill-creator"
)

log() { printf '%s\n' "$*"; }

update_refs=false
case "${1:-}" in
  --update) update_refs=true ;;
  "") ;;
  *)
    echo "Unknown argument: $1" >&2
    usage >&2
    exit 2
    ;;
esac

# ---------------------------------------------------------------------------
# Clone helpers
# ---------------------------------------------------------------------------

clone_sparse() {
  local repo="$1" ref="$2" dest="$3"
  shift 3
  log "  cloning $repo @ $ref"
  git clone --depth 1 --filter=blob:none --sparse "$repo" "$dest" >/dev/null 2>&1
  git -C "$dest" sparse-checkout set "$@" >/dev/null 2>&1
  if [[ "$ref" != "main" ]]; then
    git -C "$dest" fetch --depth 1 origin "$ref" >/dev/null 2>&1
    git -C "$dest" checkout "$ref" >/dev/null 2>&1
  fi
}

# ---------------------------------------------------------------------------
# dotnet/skills
# ---------------------------------------------------------------------------

log "dotnet/skills"

dotnet_tree="$work_dir/dotnet-skills"

# Build the sparse-checkout list from the curated selection.
sparse_paths=()
for entry in "${dotnet_skills[@]}"; do
  sparse_paths+=("plugins/${entry%%/*}/skills/${entry##*/}")
done

if [[ "$update_refs" == true ]]; then
  dotnet_ref="main"
fi

clone_sparse "$dotnet_repo" "$dotnet_ref" "$dotnet_tree" "${sparse_paths[@]}"

resolved_dotnet_ref="$(git -C "$dotnet_tree" rev-parse HEAD)"

# ---------------------------------------------------------------------------
# MicrosoftDocs/mcp
# ---------------------------------------------------------------------------

log "MicrosoftDocs/mcp"

docs_tree="$work_dir/docs-mcp"

docs_sparse=("skills")
for entry in "${docs_skills[@]}"; do
  docs_sparse+=("skills/${entry}")
done

if [[ "$update_refs" == true ]]; then
  docs_ref="main"
fi

clone_sparse "$docs_repo" "$docs_ref" "$docs_tree" "${docs_sparse[@]}"

resolved_docs_ref="$(git -C "$docs_tree" rev-parse HEAD)"

# ---------------------------------------------------------------------------
# Copy into place
# ---------------------------------------------------------------------------

log "copying skills into $skills_dir"

copied=0
for entry in "${dotnet_skills[@]}"; do
  plugin="${entry%%/*}"
  skill="${entry##*/}"
  src="$dotnet_tree/plugins/$plugin/skills/$skill"
  dest="$skills_dir/$skill"

  if [[ ! -f "$src/SKILL.md" ]]; then
    if [[ -d "$src" ]]; then
      log "  ERROR $plugin/$skill has no SKILL.md upstream (deprecated or moved)." >&2
      log "        Upstream files: $(ls -A "$src" | tr '\n' ' ')" >&2
    else
      log "  ERROR missing upstream skill: $plugin/$skill" >&2
    fi
    exit 1
  fi

  rm -rf "$dest"
  mkdir -p "$dest"
  cp -R "$src/." "$dest/"
  copied=$((copied + 1))
done

for skill in "${docs_skills[@]}"; do
  src="$docs_tree/skills/$skill"
  dest="$skills_dir/$skill"

  if [[ ! -f "$src/SKILL.md" ]]; then
    if [[ -d "$src" ]]; then
      log "  ERROR $skill has no SKILL.md upstream (deprecated or moved)." >&2
      log "        Upstream files: $(ls -A "$src" | tr '\n' ' ')" >&2
    else
      log "  ERROR missing upstream skill: MicrosoftDocs/mcp $skill" >&2
    fi
    exit 1
  fi

  rm -rf "$dest"
  mkdir -p "$dest"
  cp -R "$src/." "$dest/"
  copied=$((copied + 1))
done

# Record the upstream commits so a later sync is reproducible.
printf '%s\n' "$resolved_dotnet_ref" > "$skills_dir/.upstream-dotnet-ref"
printf '%s\n' "$resolved_docs_ref" > "$skills_dir/.upstream-docs-ref"

log ""
log "Synced $copied skills."
log "  dotnet/skills     @ $resolved_dotnet_ref"
log "  MicrosoftDocs/mcp @ $resolved_docs_ref"
log ""
log "Next: run /reload in OpenCode (or restart Cursor) to pick up changes."

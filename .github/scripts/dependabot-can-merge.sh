#!/usr/bin/env bash
# Decides whether a pull request may be merged without a person. Reads the PR's commits (the JSON from
# GET /repos/{owner}/{repo}/pulls/{number}/commits) on stdin. Exits 0 only if every commit is a signed
# Dependabot commit and every update in it is a patch or minor version.
set -euo pipefail
commits=$(cat)

if ! jq -e 'length > 0 and all(.[]; .author.login == "dependabot[bot]" and .commit.verification.verified)' <<<"$commits" >/dev/null; then
  echo "No: not every commit is a signed Dependabot commit."; exit 1
fi

messages=$(jq -r '.[].commit.message' <<<"$commits")
updates=$(grep -cE '^- dependency-name:' <<<"$messages" || true)
safe=$(grep -cE '^  update-type: version-update:semver-(patch|minor)$' <<<"$messages" || true)
if [ "$updates" -eq 0 ] || [ "$updates" -ne "$safe" ]; then
  echo "No: $safe of $updates updates are marked as patch or minor."; exit 1
fi
echo "Yes: all $updates updates are patch or minor."

#!/usr/bin/env bash
# Puts pictures of a pull request on the branch `screenshots` and prints their markdown. The working tree is not touched.
# Usage: tools/screenshots/publish.sh <pr number> <picture>...
set -euo pipefail

branch=screenshots
number=${1:?usage: publish.sh <pr number> <picture>...}
shift
[[ $number =~ ^[0-9]+$ && $# -gt 0 ]] || { echo "usage: publish.sh <pr number> <picture>..." >&2; exit 2; }

# The folder of a pull request is flat: two pictures of one name would overwrite each other.
declare -A names=()
for picture in "$@"; do
    [[ -f "$picture" ]] || { echo "publish.sh: no file $picture" >&2; exit 2; }
    name=$(basename "$picture")
    [[ -z "${names[$name]:-}" ]] || { echo "publish.sh: two pictures are named $name, rename one" >&2; exit 2; }
    names[$name]=1
done

GIT_INDEX_FILE=$(mktemp -u)
export GIT_INDEX_FILE
trap 'rm -f "$GIT_INDEX_FILE"' EXIT

# Another pull request may push between the fetch and the push: its folder is its own, so putting ours on top again is enough.
for attempt in 1 2 3 4 5; do
    git fetch -q origin "$branch" || { sleep "$attempt"; continue; }
    base=$(git rev-parse FETCH_HEAD)
    git read-tree "$base"
    for picture in "$@"; do
        blob=$(git hash-object -w -- "$picture")
        git update-index --add --cacheinfo "100644,$blob,$number/$(basename "$picture")"
    done

    commit=$(git commit-tree "$(git write-tree)" -p "$base" -m "docs(art): pictures of #$number")
    if git push -q origin "$commit:refs/heads/$branch"; then
        repository=$(git remote get-url origin | sed -E 's#^.*[:/]([^/]+/[^/]+)$#\1#; s#\.git$##')
        for picture in "$@"; do
            name=$(basename "$picture")
            link=${name//\%/%25}
            link=${link// /%20}
            link=${link//\(/%28}
            link=${link//\)/%29}
            link=${link//\#/%23}
            link=${link//\?/%3F}
            echo "![${name%.*}](https://github.com/$repository/blob/$commit/$number/$link?raw=true)"
        done
        exit 0
    fi
    sleep "$attempt"
done

echo "publish.sh: five attempts to push to $branch failed, nothing was pushed" >&2
exit 1

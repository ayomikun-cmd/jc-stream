#!/bin/bash
# The free Vercel plan keeps at most 50 container images per repository. Every deploy of this site
# pushes one image of about 133 MB. When the repository is full, the next build fails with
# "repository has reached the maximum allowed number of images" and the site stops updating.
# Vercel does not delete these images by itself, so this script keeps the newest $KEEP images
# (enough for the live site and a rollback) and deletes the rest.
#
# .github/workflows/prune-images.yml runs it every week with a Vercel token.

set -u
cd "$(dirname "$0")/.." || exit 1

KEEP="${KEEP:-10}"
REPO="${REPO:-dockerfile}"

VERCEL=$(command -v vercel || echo "/c/Users/HP/AppData/Roaming/npm/vercel.cmd")
NODE=$(command -v node)

log() { echo "$(date '+%Y-%m-%d %H:%M:%S') $*"; }

log "start (keeping the newest $KEEP images in $REPO)"

if [ -z "$NODE" ]; then log "stop: node was not found"; exit 1; fi

# The CLI prints progress lines before the JSON body, so keep only the part from the first brace.
body=$("$VERCEL" vcr image ls "$REPO" -n 100 --json 2>&1 | sed -E 's/\x1b\[[0-9;]*m//g' | sed -n '/^{/,$p')

old=$(printf '%s' "$body" | "$NODE" -e '
let s = "";
process.stdin.on("data", d => s += d).on("end", () => {
  let j;
  try { j = JSON.parse(s); } catch (e) { console.error("unreadable"); process.exit(2); }
  const keep = Number(process.argv[1] || 10);
  const images = (j.images || []).slice().sort((a, b) => new Date(b.createdAt) - new Date(a.createdAt));
  console.log(images.slice(keep).map(i => i.id + " " + i.createdAt + " " + i.tags.join(",")).join("\n"));
});' "$KEEP")

if [ $? -ne 0 ] || [ -z "$body" ]; then log "stop: the image list could not be read"; exit 1; fi
if [ -z "$old" ]; then log "nothing to delete"; exit 0; fi

failed=0
while read -r id created tags; do
  [ -z "$id" ] && continue
  # --confirm-name is the CLI's non-interactive approval for one image id.
  if "$VERCEL" vcr image rm "$REPO" "$id" --confirm-name "$id" >/dev/null 2>&1; then
    log "deleted $id (created $created, tags: ${tags:-none})"
  else
    log "could not delete $id (created $created)"
    failed=1
  fi
done <<< "$old"

log "done"
exit $failed

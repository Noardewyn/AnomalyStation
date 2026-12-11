#!/bin/sh
# Publishes the server for Linux and Windows as files of the GitHub release TAG: tools/hosting/cloud-init.sh installs the Linux one on
# a new server (docs/hosting.md), and the launcher's Versions tab downloads the one for the player's system, named with its hash in
# the manifest dist/server-build.json. Needs GitHub's gh, logged in (gh auth login):
#
#   tools/publish-server.sh v1.1.13-pre-alpha               # build both zips from the tag's commit, make the release or replace its files
#   tools/publish-server.sh v1.1.13-pre-alpha --no-build    # upload the zips built before
#
# The tag must be on GitHub already (git push origin main v1.1.13-pre-alpha): the server has to match the clients built from it. With
# ANOMALY_SIGNING_KEY set to the project's private key the servers are signed as official builds (as tools/make-client-manifest.sh
# signs the clients, but as servers: anomaly-server-v1); without it the launcher asks the player before it unpacks one.
set -eu

repo=$(cd "$(dirname "$0")/.." && pwd)
cd "$repo"
tag=${1:?usage: tools/publish-server.sh TAG [--no-build]}
version=$(sed -n 's:.*<Version>\(.*\)</Version>.*:\1:p' Version.props | head -1)
[ "$tag" = "v$version" ] || { echo "publish-server: $tag is not this checkout's version v$version" >&2; exit 1; }
rids="linux-x64 win-x64"
if [ "${2:-}" != --no-build ]; then
    [ "$(git rev-parse HEAD)" = "$(git rev-parse "$tag^{commit}")" ] || { echo "publish-server: HEAD is not $tag; check the tag out first" >&2; exit 1; }
    for rid in $rids; do tools/build-server.sh "$rid"; done
fi
[ -n "${ANOMALY_SIGNING_KEY:-}" ] || echo "publish-server: ANOMALY_SIGNING_KEY is not set: the servers go out unsigned" >&2

slug=$(gh repo view --json nameWithOwner -q .nameWithOwner)
manifest=dist/server-build.json
entries=
for rid in $rids; do
    zip=AnomalyStation-server-$rid.zip
    test -s "dist/$zip" || { echo "publish-server: dist/$zip is missing (run without --no-build)" >&2; exit 1; }
    sha=$(sha256sum "dist/$zip" | cut -d' ' -f1)
    signature=
    if [ -n "${ANOMALY_SIGNING_KEY:-}" ]; then
        signature=$(printf 'anomaly-server-v1\n%s\n%s\n%s' "$version" "$rid" "$sha" | openssl dgst -sha256 -sign "$ANOMALY_SIGNING_KEY" | base64 | tr -d '\r\n')
        [ -n "$signature" ] || { echo "publish-server: signing failed" >&2; exit 1; }
    fi
    case $rid in win-*) run=run-server.cmd ;; *) run=run-server.sh ;; esac
    [ -z "$entries" ] || entries="$entries,"
    entries="$entries
    \"$rid\": { \"url\": \"https://github.com/$slug/releases/download/$tag/$zip\", \"sha256\": \"$sha\", \"size\": $(wc -c < "dist/$zip" | tr -d ' '), \"executable\": \"server-$rid/$run\"${signature:+, \"signature\": \"$signature\"} }"
done
printf '{\n  "version": "%s",\n  "downloads": {%s\n  }\n}\n' "$version" "$entries" > "$manifest"

set -- dist/AnomalyStation-server-linux-x64.zip dist/AnomalyStation-server-win-x64.zip "$manifest" tools/hosting/install-server.sh
if gh release view "$tag" >/dev/null 2>&1; then
    gh release upload "$tag" "$@" --clobber
else
    gh release create "$tag" "$@" --verify-tag --title "$tag" --notes "Anomaly Station server release"
fi
echo "publish-server: OK, $tag"

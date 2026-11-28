#!/bin/sh
# Builds the Linux server and installs it on a VPS over SSH, or updates it there (docs/hosting.md):
#
#   tools/deploy-server.sh root@203.0.113.5               # build dist/AnomalyStation-server-linux-x64.zip, upload it, install or update, restart
#   tools/deploy-server.sh root@203.0.113.5 --no-build    # upload the zip built before
#
# The user on the VPS is root or may sudo. The server's config/ and data/ there stay as they are (tools/hosting/install-server.sh), but for
# config/client-build.json: when the GitHub release of this checkout's version has one (tools/publish-clients.sh), it replaces the server's, so
# the launcher downloads that release's game clients. ANOMALY_KEEP_CLIENT_BUILD=1 leaves the server's own (clients hosted elsewhere).
set -eu

repo=$(cd "$(dirname "$0")/.." && pwd)
host=${1:?usage: tools/deploy-server.sh USER@HOST [--no-build]}
[ "${2:-}" = --no-build ] || "$repo/tools/build-server.sh" linux-x64
zip=$repo/dist/AnomalyStation-server-linux-x64.zip
test -s "$zip" || { echo "deploy-server: $zip is missing (run without --no-build)" >&2; exit 1; }

version=$(sed -n 's:.*<Version>\(.*\)</Version>.*:\1:p' "$repo/Version.props" | head -1)
manifest=$(mktemp)
trap 'rm -f "$manifest"' EXIT
# the repository is public, so the release's files download without gh or a token
if [ -z "${ANOMALY_KEEP_CLIENT_BUILD:-}" ] && curl -fsSL -o "$manifest" "https://github.com/Noardewyn/AnomalyStation/releases/download/v$version/client-build.json"; then
    scp "$manifest" "$host:/tmp/client-build.json"
    extra=/tmp/client-build.json
else
    echo "deploy-server: the server keeps its own config/client-build.json (no client-build.json in the release v$version)" >&2
    extra=
fi
scp "$zip" "$repo/tools/hosting/install-server.sh" "$host:/tmp/"
ssh -t "$host" "sudo sh /tmp/install-server.sh /tmp/AnomalyStation-server-linux-x64.zip $extra && rm -f /tmp/install-server.sh /tmp/AnomalyStation-server-linux-x64.zip $extra"

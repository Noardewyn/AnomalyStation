# Sourced by the campaign scripts. Finds the main checkout from any worktree (the git common directory's parent) and the
# reference trees next to it, and makes this machine's scratch folder.
#   R         the main checkout (where .claude/worktrees/<branch> live)
#   TG, OD    tgstation (snapshot 1d99bd7f, read-only) and OpenDream, next to the checkout unless set
#   C         this machine's campaign scratch: the heavy-run lock, the logs, the shots (git-ignored)
R=$(cd "$(git -C "$(dirname "${BASH_SOURCE[0]}")" rev-parse --path-format=absolute --git-common-dir)/.." && pwd)
TG=${TG:-$(cd "$R/.." && pwd)/tgstation}
OD=${OD:-$(cd "$R/.." && pwd)/OpenDream}
C=${CAMPAIGN_DIR:-$R/.claude/campaign}
mkdir -p "$C/logs"

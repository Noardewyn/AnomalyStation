---
name: pr-review
description: Review a GitHub pull request of this repository and write an "Automated code review" verdict in English (approved or not, blockers, minor notes, fit with the project's ideology, code quality, security, build and test results). Use when the user gives a PR number or URL and asks to review it, check it, or give a verdict. Pass --post to also post the verdict as a PR comment.
argument-hint: <PR number or URL> [--post]
---

# PR review

Review the pull request named in the arguments (`$ARGUMENTS`) and write one verdict in the exact format below. Work in English.
Do not change the user's working tree or current branch. Do not push, approve, merge or close anything on GitHub.

## 1. Gather

```bash
gh pr view <PR> --json number,title,author,body,baseRefName,headRefName,headRefOid,isCrossRepository,files,additions,deletions,commits,url
gh pr diff <PR>
gh pr checks <PR>          # CI state; "no checks" is fine
```

Read the whole diff. For a changed file whose diff alone is unclear, read the surrounding code (`gh api` or the worktree from step 3).

## 2. Read the project rules

- `CLAUDE.md` (mission, how to work).
- `docs/ai/DECISIONS.md` (the owner's decisions; the source of truth).
- For changes under `src/Core/`: the parts of `docs/ai/translation-rules.md` and `docs/ai/specs/waiting-model.md` that the change touches.
- For a ported mechanic: the matching tg code in `../tgstation/` (read-only), to check numbers, formulas and order of events.

The ideology checks, in order of weight:
- Reference-first: tg logic is ported, not invented; a real deviation is listed in `docs/ai/DEVIATIONS.md`.
- `src/Core/` has no Godot dependency; the server stays a pure .NET process.
- A ported mechanic comes with its visuals (icon states, overlays, flicks) and sounds.
- No Goonstation code, no paid services, `../tgstation/` untouched.
- A player-visible change adds a line under `## [Unreleased]` in `CHANGELOG.md`.
- Code comments say what and why, never who asked or when; no AI attribution or `D###`/`DV###` ids in commit messages.
- New 3D models needed are listed in `docs/ai/required-models.md`.

## 3. Security pass (before running anything)

Check the diff for:
- build or tool hooks: `.csproj`, `.props`, `.targets`, `Directory.Build.*`, `nuget.config`, `.github/workflows/`, `tools/*.sh`, Godot export or editor scripts;
- process start, shell calls, downloads, new network endpoints, file deletes outside the game's own folders;
- secrets, tokens, IPs or keys committed; obfuscated or encoded blobs; new package references (name typos, unknown feeds);
- server trust: client input used without validation (wire messages, admin verbs, file paths from the client), unbounded allocations a client can trigger.

A malicious or clearly unsafe change is a blocker; then skip step 4 and say why.

## 4. Build and test

The PR is untrusted code. If its author is not the repository owner (`Noardewyn`) or `isCrossRepository` is true, ask the user before building or running it.

Check out the PR head into a temporary worktree, never into the user's tree:

```bash
git fetch origin pull/<N>/head:refs/review/pr-<N>
git worktree add --detach .claude/worktrees/pr-review-<N> refs/review/pr-<N>
cd .claude/worktrees/pr-review-<N>
dotnet build AnomalyStation.sln -nologo -v q            # must be 0 warnings, 0 errors
dotnet test AnomalyStation.sln --no-build --filter "<filter for the touched area>"
```

- Pick the test filter from the changed files (namespace or class names, `FullyQualifiedName~...`). If the change is wide, run `tools/test-quick.sh` (everything but `Category=Meta`, a few minutes); run it in the background when it may pass two minutes.
- The worktree has no `godot/assets/tg` (git-ignored, generated); tests that need icons skip silently. Never link a real folder into the worktree by junction or symlink: removing the worktree with `--force` would empty the link's target.
- Never stop a running `Anomaly.Server`/`Ss3d.Server` process; the worktree builds into its own `bin`, so it does not clash.
- Clean up afterwards: `git worktree remove .claude/worktrees/pr-review-<N>` (add `--force` only after checking the folder holds no links), then `git update-ref -d refs/review/pr-<N>`.

## 5. Verdict

**Approved** only when there are no blockers, the build is clean and the tests that ran pass. If the build or tests could not run, the verdict is **Not approved** and the last section says why.

Blockers are problems that must not reach `main`: wrong behaviour, a crash or data loss, a security hole, a broken build or failing test, a breach of a DECISIONS.md decision or of the reference-first rule without a registered deviation. Everything else is a minor note. Cite `path:line` for each item.

Brevity: the verdict is read by a busy person. Keep the whole verdict under about 300 words. One line per list item (at most about 25 words: the problem and its place, not how you found it). Merge related problems into one item. At most 3 minor notes, the most useful ones; drop the rest. No background, no praise, no repeating a point in two sections. After the verdict, add at most two lines of your own (for example something the user must act on outside the PR).

Write exactly this (sections with nothing in them say `None.`):

```markdown
## Automated code review

**Verdict:** ✅ Approved | ❌ Not approved

**Pull request:** #<N> <title>

**Summary:** <what the PR does, at most 2 sentences>

**Blockers:**
- <critical problem, path:line>

**Minor notes:**
- <non-blocking suggestion, path:line>

**Project ideology:** Yes | No. <one short sentence; only the most striking point>

**Code quality:** <at most 2 sentences>

**Security:** <no vulnerabilities or malicious code found | what was found, one line>

**Does it work:** <one line: build result, tests run with pass/fail counts, CI state>

**Additional recommendations:**
- <how the author can make the next PR better, drawn from this PR's problems>
```

Additional recommendations are advice on process for the author's future PRs, not a repeat of the blockers. Examples: smaller PRs, one feature each; run `tools/test-quick.sh` on the final commit; regenerate generated files; ask about an owner decision before building on its replacement. At most 3 items, one line each; `None.` when the PR gives no reason for advice.

Print the verdict to the user as its raw Markdown source inside one fenced block (opened with ````` ````markdown ````` and closed with ````` ```` `````, four backticks so the verdict's own code spans and blocks don't end it), ready to copy into GitHub; nothing else goes inside the block. If the arguments contain `--post`, also post it: write it to a file in the scratchpad and run `gh pr comment <N> --body-file <file>`, then give the comment's URL. Without `--post`, do not post anything.

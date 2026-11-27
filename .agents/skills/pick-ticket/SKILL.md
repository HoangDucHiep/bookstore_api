---
name: pick-ticket
description: Pick the next easy GitHub ticket labelled agent:antigravity, implement it on its own branch, run build and tests, and open a PR. Use when the user says "pick ticket", "next ticket", or names a ticket number to implement.
---

# Pick Ticket (Antigravity)

You implement **easy** tickets for this repo. Hard work belongs to Claude Code. Read `docs/agents/routing.md` before starting; it decides what you may and may not do.

## 1. Choose the ticket

- If the user named an issue number, use it. Check it carries `agent:antigravity`; if not, stop and tell the user.
- Otherwise list candidates: `gh issue list --state open --label agent:antigravity --label ready-for-agent --json number,title`.
- Drop any issue with an open blocker: `gh api repos/HoangDucHiep/bookstore_api/issues/<n> --jq .issue_dependencies_summary.blocked_by` must print `0`.
- Drop any issue with an assignee. Take the lowest number left.
- Claim it: `gh issue edit <n> --add-assignee @me`. State the issue number and title to the user.

## 2. Load context

Read, in this order: the full issue (`gh issue view <n> --comments`), the `PRD.md` sections the issue mentions, `GLOSSARY.md`, any ADR in `docs/adr/` touching the area. Then read the existing code that already does something similar: **copy its pattern**, don't invent a new one.

`AGENTS.md` rules always apply. Use glossary terms in names, tests and commit messages.

## 3. Check you should be doing this

Hand the ticket back (see "Hand back" below) if any of these is true:

- It touches money, stock, coupons, VNPay, auth/tokens, order status, upload validation, or a large schema change.
- There is no existing pattern to copy and you would have to design one.
- It is ambiguous or contradicts `PRD.md`, `GLOSSARY.md` or an ADR.

## 4. Implement

- `git switch main && git pull`, then `git switch -c feat/<n>-<short-slug>`.
- Use the `tdd` skill: the ticket's acceptance criteria are the seams to test. One test, then the code that passes it, then the next.
- Keep the change to what the ticket asks. No extra features, no new libraries.
- Run `dotnet build` and `dotnet test` until both are green. If they're still red after 2 honest attempts, hand back.
- Run `dotnet format`.

## 5. Ship

- Commit with Conventional Commits, e.g. `feat(cart): add cart item quantity update`.
- `git push -u origin HEAD`.
- `gh pr create --fill --body` with: what changed, how to test it, and `Closes #<n>`.
- Comment on the issue with the PR link. Tell the user the PR is ready for their review.
- Never merge the PR yourself. Never push to `main`. Never `--force`.

## Hand back

When you stop, don't leave half-done code on `main`:

1. `gh issue edit <n> --remove-label agent:antigravity --add-label agent:claude --remove-assignee @me`
2. `gh issue comment <n> --body "<why you stopped, what you found, what is on branch feat/<n>-... if anything>"`
3. Tell the user the ticket moved to Claude Code and why.

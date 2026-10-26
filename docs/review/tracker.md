# Review tracker

## Status (2026-10-26)

- **Phase:** 1, prepare. The packet script, scope, outreach email and criteria are in the PR from branch
  `review/202610-packet`.
- **Decided (2026-10-26):** Joe approved the messaging. Ask for flat-fee quotes and don't name a budget in the
  email (Joe has a private ceiling, kept out of the repo). Send the packet by November 13 and ask for the memo by
  December 4, before year-end payroll. Decide the 2027 re-review after this one; if yes, February 2027.
- **Waiting on Joe:** merge the PR.
- **Next:** phase 2: research candidates into `docs/review/candidates.md` when Joe asks, aiming for two or three
  quotes. Reaching out in early November keeps the November 13 send date.

To rebuild the packet: start the site (`dotnet run --project src/Pay.Web`), then
`python tools/review/packet.py --pdf`. It writes `out/review-packet/` (git-ignored). Build it from a clean, committed
tree; the packet warns otherwise.

## Candidates

Record outcomes only: no fees, no private correspondence, no personal contact details.

| Candidate | Credential | Contacted | Reply | Quote | Decision |
| --- | --- | --- | --- | --- | --- |

## Credential verification

| Reviewer | Lookup URL | Checked on | Result |
| --- | --- | --- | --- |

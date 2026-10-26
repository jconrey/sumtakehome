# Review tracker

## Status (2026-10-26)

- **Phase:** 2, find a reviewer. Phase 1 merged in PR #15. Candidates are researched in
  `docs/review/candidates.md` (branch `review/202610-candidates`).
- **Decided (2026-10-26):** Joe approved the messaging. Ask for flat-fee quotes and don't name a budget in the
  email (Joe has a private ceiling, kept out of the repo). Send the packet by November 13 and ask for the memo by
  December 4, before year-end payroll. Decide the 2027 re-review after this one; if yes, February 2027.
- **Waiting on Joe:** pick who to contact from the shortlist and send the outreach email; say whether to search the
  NAEA and PayrollOrg directories (that means submitting their search forms).
- **Next:** when Joe reports replies, record them below; verify the chosen reviewer's credential before signing.
  Reaching out in early November keeps the November 13 send date.

To rebuild the packet: start the site (`dotnet run --project src/Pay.Web`), then
`python tools/review/packet.py --pdf`. It writes `out/review-packet/` (git-ignored). Build it from a clean, committed
tree; the packet warns otherwise.

## Candidates

Record outcomes only: no fees, no private correspondence, no personal contact details.

| Candidate | Credential | Contacted | Reply | Quote | Decision |
| --- | --- | --- | --- | --- | --- |
| Strategic Payroll Solutions | CPP (stated) | not yet | | | |
| Yeo & Yeo | CPA firm with a CPP (stated) | not yet | | | |
| ClearCourse Consulting | not stated | not yet | | | |

## Credential verification

| Reviewer | Lookup URL | Checked on | Result |
| --- | --- | --- | --- |

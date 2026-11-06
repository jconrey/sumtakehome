# Review tracker

## Status (2026-11-06)

- **On hold.** Joe paused the paid review until traffic justifies it (triggers in `docs/architecture.md`,
  "Credentialed review: on hold"). Strategic Payroll Solutions: Joe told them on 2026-11-06 that it's paused;
  not pursued for the named-reviewer role. Grube CPA: Joe is letting them know the timing is now flexible; a quote or a
  short paid spot-check without public credit is still welcome.
- **When it restarts:** rebuild the packet for the year in question, move the dates, and check every candidate's
  credential again.

## Status (2026-11-03)

- **Outreach email updated:** asks for an active credential (and the name it's listed under) up front, accepts a flat
  fee or an hourly rate with a not-to-exceed estimate, and asks about Washington and Alaska experience.
- **Next:** contact local candidates (DMLO CPAs in Jeffersonville; a referral through the Kentuckiana payroll
  chapter, whose website is down) and Yeo & Yeo. Strategic Payroll Solutions: Joe to decide after its reply
  about the credential requirement.

## Status (2026-10-29)

- **2026-10-29:** Joe met Shala Druin (Strategic Payroll Solutions). Her proposal is hourly and phased: Phase 1 is
  federal plus Alaska; Washington and the other no-income-tax states are a later phase. It doesn't yet cover the
  fix-confirmation round or permission to be named. Joe's reply asks for Washington in Phase 1, the missing
  deliverables, naming permission, a not-to-exceed estimate, and a core set of 15 scenarios (PR #21).
- **Credential:** not yet verified. Joe searched PayrollOrg's Directory of Certificants for "Shala Druin" on
  2026-10-29 and found no listing; it may be under another name. The reply asks for her PayrollOrg badge link or
  the name on her certification.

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
| Marcy Grube, CPA (Grube CPA, Inc.) | [Indiana Professional Licensing Agency lookup](https://mylicense.in.gov/EVerification/Search.aspx) | 2026-11-03 | Certified Public Accountant, active. Checked before the firm names its reviewer; recheck whoever it names. |
| Strategic Payroll Solutions | CPP (stated) | 2026-10-28 | met 2026-10-29; proposal received 2026-10-29 (hourly, phased) | received; Phase 1 estimate to follow | pending Joe |
| Yeo & Yeo | CPA firm with a CPP (stated) | not yet | | | |
| ClearCourse Consulting | not stated | not yet | | | |
| Grube CPA, Inc. (New Albany, IN) | CPA (Marcy Grube, per the firm's About page) | 2026-11-02 | replied 2026-11-02 offering a paid consultation; Joe sent the project description and questions 2026-11-03 | not yet | |

## Credential verification

| Reviewer | Lookup URL | Checked on | Result |
| --- | --- | --- | --- |
| Marcy Grube, CPA (Grube CPA, Inc.) | [Indiana Professional Licensing Agency lookup](https://mylicense.in.gov/EVerification/Search.aspx) | 2026-11-03 | Certified Public Accountant, active. Checked before the firm names its reviewer; recheck whoever it names. |

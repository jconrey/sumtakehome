# Google Search Console and Ahrefs: plan for the session that sets them up

This is the brief for a Claude Code session that connects sumtakehome.com to Google Search Console and Ahrefs,
which is Phase 1 build-order step 8 in `docs/architecture.md`. Read `CLAUDE.md` and `docs/architecture.md` first.
Joe owns every account, every login and every decision that costs money; this session prepares, runs the steps he
approves, and records what was done.

## Done means

1. Search Console has a **Domain property** for `sumtakehome.com` (it covers `www`, `http` and `https`), verified by a
   DNS TXT record, with the sitemap submitted and read without errors.
2. Every live page has been inspected in Search Console and requested for indexing.
3. Ahrefs has a project for `sumtakehome.com` with:
   - rank tracking for each live page's main keyword (plus the abbreviation and hourly variants);
   - a site audit with no unexplained errors;
   - Search Console connected, if Joe chooses to.
4. `docs/search-setup.md` ends with a dated "Status" section saying what's set up, what's tracked, and what's next.
   Keep it current after every session.

## Facts this session can rely on (as of October 26, 2026)

- **Site:** static HTML on Azure Static Web Apps. `https://sumtakehome.com` is the canonical host; `www` and the
  azurestaticapps.net host 301-redirect to it (README, "Hosting").
- **Pages:** `https://sumtakehome.com/sitemap.xml` lists every live page. It's generated from
  `src/Pay.Web/Site/SiteCatalog.cs` (`LivePaths`), and `robots.txt` allows everything and points to it. At the time of
  writing that's 16 URLs: `/`, nine state pages, `/methodology`, `/sources`, `/changelog`, `/about`, `/contact` and
  `/privacy`. Read the live sitemap rather than trusting this count.
- **Canonicals:** each page sets `<link rel="canonical">` to `https://sumtakehome.com` plus its path (in
  `Pages/Shared/_Layout.cshtml`).
- **DNS:** an Azure DNS zone `sumtakehome.com` in resource group `rg-sumtakehome`, subscription **F W Steward**. GoDaddy
  is only the registrar. The zone already holds Microsoft 365 email records (MX, SPF, DMARC, DKIM and others) that must
  not change; see README, "Hosting".
- **Ahrefs connector:** this environment has Ahrefs tools (named `mcp__claude_ai_Ahrefs__*`). Load the `doc` tool's
  help for a tool before its first use, and render results the way its metadata asks.
- **Keywords:** the plan's target is each state's "<state> paycheck calculator" term (about 153 state terms, ~425K
  searches a month in total, per `docs/architecture.md`), plus the national and tool terms. No keyword list is
  checked into the repo; build it from `SiteCatalog.cs` and Ahrefs' Keywords Explorer.

## Phases

### 1. Google Search Console (Joe signs in; this session handles DNS)

1. Joe opens Search Console with the Google account that should own the property, adds a **Domain** property for
   `sumtakehome.com`, and copies the TXT verification value (`google-site-verification=...`). He pastes the value to
   this session. Never ask for or handle his Google password.
2. Before changing DNS, show Joe the exact command and get a yes. Add the value to the **existing** apex TXT record
   set; the record set already holds SPF and Microsoft verification values. Don't replace the set:

   ```bash
   MSYS_NO_PATHCONV=1 az network dns record-set txt add-record \
     -z sumtakehome.com -g rg-sumtakehome --subscription "F W Steward" -n @ \
     -v "google-site-verification=..."
   ```

   (`MSYS_NO_PATHCONV=1` stops Git Bash on Windows from rewriting arguments that start with `/`.)
3. Confirm it's public before Joe clicks Verify: `nslookup -type=TXT sumtakehome.com 8.8.8.8` should list the new
   value next to the existing SPF and Microsoft values. Also confirm the MX records are unchanged.
4. After verification, Joe submits `https://sumtakehome.com/sitemap.xml` under Sitemaps; this session can't reach
   Search Console's UI. Ask Joe to report the status Google shows and the number of discovered pages.
5. Joe uses URL Inspection → Request indexing for `/` and each state page. Request each page once, even though
   the sitemap would get them found eventually.
6. Optional, Joe's call: add **Bing Webmaster Tools** by importing the Search Console property. It needs no extra
   DNS.

Record in the Status section: the property type, the date verified, the sitemap status, and which pages were
requested. Remove the TXT value only if Joe asks; Google re-checks it, so leave it in place.

### 2. Ahrefs (check limits first; Joe approves anything that uses credits)

1. Call `subscription-info-limits-and-usage` and tell Joe the plan's limits and what the steps below will use
   (projects, tracked keywords, audit credits). Wait for his go-ahead before creating anything.
2. **Project:** check `management-projects` for an existing `sumtakehome.com` project before creating one with
   `management-projects-create`. Use the domain as the target and the U.S. as the location; check
   `management-locations` for the right location code.
3. **Keyword list:** one row per live page, from `SiteCatalog.cs`. For a state page that's its main term ("texas
   paycheck calculator"), plus the abbreviation ("tx paycheck calculator") and the hourly variant ("texas hourly
   paycheck calculator"), because `CLAUDE.md` says those searches are covered by the toggle, title and FAQ, not by
   separate pages. The national page gets "paycheck calculator", "take home pay calculator" and "salary paycheck
   calculator". Pull search volumes with `keywords-explorer-overview` (U.S.).
   - Show Joe the list with volumes before adding it, and keep it to what the plan's limits allow.
   - Save it as `docs/keywords/tracked.csv` (keyword, page URL, volume, date), so the next session knows what's
     tracked and why.
4. Add the approved list with `management-project-keywords-add`. Tag each keyword with its page and with `live`, so
   planned pages can be added later, tagged `planned`, without mixing reports
   (`management-project-keywords-tags`).
5. **Competitors (optional, Joe's call):** propose 3–5 sites that rank for these terms. Find them with
   `serp-overview` on a few state keywords. Add only the ones Joe picks, with `management-project-competitors-create`.
6. **Site audit:** if the project includes one, or Joe sets it up in Ahrefs' UI, read the results with
   `site-audit-issues`.
   - Expect a clean audit: static pages, canonicals and a sitemap.
   - For each real issue, open a normal branch and PR in this repo, following `CLAUDE.md`'s checks before a pull
     request.
   - Treat audit warnings about the azurestaticapps.net host or the `www` redirect as expected; they're intentional.
7. **Search Console in Ahrefs (optional):** connecting it gives Ahrefs Google's real click and impression data (the
   `gsc-*` tools). Joe does this in Ahrefs' UI with the Google account from phase 1. Afterwards, confirm with
   `gsc-pages` that the site's pages appear.

### 3. First readout (a week or two after phase 1)

- From Search Console (Joe reports, or via the Ahrefs `gsc-*` tools if connected): indexed pages versus the
  sitemap, pages excluded and why, and the first queries and impressions.
- From Ahrefs: `rank-tracker-overview` for the tracked keywords; most will show no position yet, which is
  normal for a new domain.
- Write a short dated readout in the Status section: what's indexed, what isn't and why, any issue worth a PR, and
  what to check next and when.
- Don't change page titles, copy or URLs to chase rankings in this session. URLs never change after launch
  (`CLAUDE.md`). Content changes go through their own PRs, with Joe's say-so.

## Rules for this session

- DNS changes only with Joe's yes for the exact command, and only additions to the apex TXT set. Never touch MX,
  SPF, DMARC, DKIM, the alias A record or the `www` CNAME.
- Joe does every sign-in, every account change and anything in a web UI that this session can't do with a tool. Don't
  ask for passwords, tokens or API keys. The Search Console verification value isn't secret, and is fine to handle.
- Anything that uses Ahrefs credits or plan limits needs Joe's approval first: creating projects, adding keywords
  or competitors, starting audits.
- Code changes (fixing an audit issue, a missing tag) follow `CLAUDE.md`: a branch, a PR, both test suites green,
  phone and desktop, light and dark. Joe merges.
- Record what was done and when in the Status section at the bottom of this file, in the same PR as any repo
  change, or on its own small PR.

## Status

(Update this section at the end of each session: date, what's set up, what's tracked, what's waiting on Joe.)

### October 26, 2026: phase 1 mostly done

- **Search Console:** Domain property `sc-domain:sumtakehome.com`, verified October 26, 2026 by DNS TXT record, under
  the same Google account that owns `sumtakeoff.com`.
- **DNS:** added `google-site-verification=OGKCB9ncrOnxJakgic_8hInj9UUSqcUmxkML4Z74GHE` to the apex TXT set in the
  Azure zone (TTL 3600). The SPF, `NETORGFT21255933.onmicrosoft.com` and `_rgkic58x829hgl9n0sit4cmr26vu1al` values and
  the MX records were unchanged afterwards. Leave the Google value in place.
- **Sitemap:** `https://sumtakehome.com/sitemap.xml` submitted October 26: status Success, 16 discovered pages.
- **Request indexing:** done October 26 for `/`, `/alaska-paycheck-calculator` and `/florida-paycheck-calculator`,
  when Google's daily quota stopped it at Nevada. On October 27, URL Inspection already showed Nevada, New Hampshire,
  South Dakota, Texas, Washington and Wyoming as indexed (found through the sitemap), so only
  `/tennessee-paycheck-calculator` was requested. Every home and state page is now indexed or requested.
- **Waiting on Joe:** Bing Webmaster Tools import is still his call.
- **Ahrefs plan:** Lite, billed monthly; 200,000 API units a month, resetting on the 16th. About 100,000 were left on
  October 26 after this session's 660-unit volume lookup.
- **Ahrefs project:** "Sumtakehome", ID `10594097` (`sumtakehome.com/`, subdomains, http and https), created October 26.
  Verified October 26 by connecting Search Console (joe.conrey@gmail.com) in the project's settings. Ahrefs had no
  Search Console data yet that day; check `gsc-pages` in the first readout.
- **Rank tracking:** 26 keywords, United States, English, listed with volumes in `docs/keywords/tracked.csv`. Each is
  tagged `live` plus its page's slug (`home` for `/`). The hourly variants for Alaska, New Hampshire, South Dakota and
  Wyoming were left out because Ahrefs shows zero U.S. searches for them; recheck them in January.
- **Competitors:** smartasset.com, paycheckcity.com, paycheckmanager.com and adp.com (whole domains), added October 26.
  Found with `serp-overview` on the Texas, Florida and Tennessee terms. joinotto.com (#1 for Tennessee) was a candidate
  and was left out.
- **Site audit:** first crawl October 26, run weekly on Mondays at 6:00 AM (GMT-4). Health score 100, 0 errors, 19
  internal pages. Six issues:
  - Open Graph tags incomplete (16 pages; no `og:image`) and X card missing (16 pages; no `twitter:card`). Both are
    real but minor. Fixed October 26 by adding `og:image` (a site-wide 1200x630 image, source in `tools/og-image/`)
    and `twitter:card` to the layout; the next weekly crawl should clear both.
  - Title too long (9 warnings): the state pages, 71 to 79 characters, in the format `CLAUDE.md` sets. The search term
    leads the title, so truncation only loses the suffix. It's Joe's call whether to shorten it.
  - 3XX redirect (3), HTTP to HTTPS (2) and redirect chain (1): the `http` and `www` hosts, intentional. The chain
    is `http://www` to `https://www` to the apex.
- **Next:** confirm the November 2 weekly crawl cleared the two social-tag issues (the fix deployed October 26);
  first readout (phase 3) around November 9.

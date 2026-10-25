# SumTakeHome

Free paycheck calculators for every state: [sumtakehome.com](https://sumtakehome.com).
A brand of F. W. Steward, LLC. Sister site to [SumTakeoff](https://sumtakeoff.com), built the same way.

ASP.NET Core Razor Pages rendered to static HTML and hosted on Azure Static Web Apps.
See [docs/architecture.md](docs/architecture.md) for the plan and [CLAUDE.md](CLAUDE.md) for the rules for the
tax engine and tax data.

## Run it

Requires the .NET 10 SDK and Node 20+.

```bash
dotnet run --project src/Pay.Web         # http://localhost:5215
dotnet test SumTakeHome.slnx             # C# engine tests
npm test                                 # JavaScript engine tests (same test vectors)
```

## Hosting (set up October 2026)

Deploys are on: every pull request gets its own preview URL, posted as a comment, and merging to `main`
publishes the site.

- **Static Web App** `sumtakehome` (Free plan), resource group `rg-sumtakehome`, East US 2, in the
  **F W Steward** subscription (Pay-As-You-Go). Default host
  `delightful-mud-01fe8150f.3.azurestaticapps.net`.
- **GitHub:** secret `AZURE_STATIC_WEB_APPS_API_TOKEN` (the app's deployment token) and variable
  `SWA_ENABLED` = `true`. To rotate the token, run `az staticwebapp secrets reset-api-key` on the app, then
  pipe the new one straight into the secret:
  `az staticwebapp secrets list -n sumtakehome -g rg-sumtakehome --subscription "F W Steward" --query properties.apiKey -o tsv | gh secret set AZURE_STATIC_WEB_APPS_API_TOKEN`
- **Domains:** `sumtakehome.com` (the app's default domain) and `www.sumtakehome.com`. Because
  `sumtakehome.com` is the default, Azure 301-redirects `www` and the azurestaticapps.net host to it.
- **DNS** is an Azure DNS zone `sumtakehome.com` in `rg-sumtakehome`; GoDaddy (the registrar) points its
  nameservers at `ns1-09.azure-dns.com`, `ns2-09.azure-dns.net`, `ns3-09.azure-dns.org` and
  `ns4-09.azure-dns.info`. The bare domain is an alias A record to the Static Web App; `www` is a CNAME to
  the default host.
- **Email:** `info@sumtakehome.com` is a Microsoft 365 mailbox bought through GoDaddy. Its records were
  copied into the Azure zone when DNS moved and must stay there: MX (`mx1`/`mx2`/`mx3-usg2.ppe-hosted.com`),
  SPF and Microsoft verification TXT, `_dmarc`, DKIM `selector1`/`selector2._domainkey`, `autodiscover`,
  `msoid`, `email`, and the `sip`/`lyncdiscover` CNAMEs and SRV records. If GoDaddy or Microsoft asks for
  a new email record, add it in the Azure zone, not at GoDaddy.

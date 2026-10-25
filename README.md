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

## Turning on deploys (one time)

1. In the Azure portal, create a **Static Web App** (Free plan). For deployment source choose **Other**.
2. Open it, choose **Manage deployment token**, and copy the token.
3. In this GitHub repo: Settings → Secrets and variables → Actions:
   - New repository **secret** `AZURE_STATIC_WEB_APPS_API_TOKEN` = the token
   - New repository **variable** `SWA_ENABLED` = `true`
4. Push to `main` (or re-run the workflow). Every pull request then gets its own preview URL,
   posted as a comment, and merging publishes the site.
5. In the Static Web App, add the custom domain `sumtakehome.com` and create the DNS records it asks for
   at your registrar.
